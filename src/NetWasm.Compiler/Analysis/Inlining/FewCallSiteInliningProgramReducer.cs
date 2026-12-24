// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// Under the speed policy, chooses to inline a callee that only a few calls in the whole program make, each outside its
// caller's loops, at every one of them. Binaryen inlines a function with one caller whatever its size, so a large
// helper one benchmark or one library path calls is inlined there; a second caller anywhere in the program leaves it a
// call at both (Matrix4x4's multiplication, 179 instructions, which two benchmark cases call, runs 16-23% fewer
// instructions a case inlined at both). Inlined at both calls, the callee is gone, and the program grows by the
// callee's size for each call past the first, which the growth bound caps.
//
// Only a callee whose optimized body makes no call the compiler emits as one is chosen: inlining it then adds no call
// site anywhere, so no other function loses its single caller. Nor is a callee with a loop: Wasmtime compiles the same
// loop worse once it is inlined into a larger function (Cranelift recomputes a loop-invariant `x - constant`, such as a
// vector loop's bound, inside the loop: bytecodealliance/wasmtime#15654), so the inlined loops of span searches ran up
// to 17% more instructions, where no loop-free callee cost a case more than 0.7%.
//
// Each chosen call's caller is optimized again (this reduction runs first among the optimizations, whose changes a
// round always takes), where the resolver takes the call under every check it applies to any other
// (ProgramInliningChoices); a call it declines stays a call and is not chosen again, so the reductions end. Only a
// direct call of a method that is not virtual counts as a site; a callee that is also constructed, has its address
// taken, is called from a loop or recursively, is a known-argument copy, or is called from outside the program's IL (a
// root, an export, the entry point) is left as it is, since inlining it would not remove it.
internal sealed class FewCallSiteInliningProgramReducer(
    IProgramInliningChooser choices,
    ICompilerHandledCallClassifier handledCalls) : IReachableProgramReducer
{
    private readonly IProgramInliningChooser _choices = choices ?? throw new ArgumentNullException(nameof(choices));
    private readonly ICompilerHandledCallClassifier _handledCalls =
        handledCalls ?? throw new ArgumentNullException(nameof(handledCalls));

    // The most calls a chosen callee may have.
    internal const int MaximumCallSites = 2;

    // The most instructions the program may grow by for one callee: its optimized size for each call past the first,
    // without its nops, which emit nothing (as every inlining size bound counts).
    internal const int MaximumGrowth = 1024;

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var bodies = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName, StringComparer.Ordinal)
            .OrderBy(static body => body.Method.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        var boundary = roots.Methods.Concat(roots.InvokedMethods).Concat(program.Exports.Select(static export => export.Method))
            .ToHashSet();
        if (program.EntryPoint is not null) boundary.Add(program.EntryPoint.Key);
        var byName = bodies.ToDictionary(static body => body.Method.CanonicalName, StringComparer.Ordinal);
        // Each callee's callers, one entry a call, and the callees a reference other than a counted call leaves in place.
        var sites = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var body in bodies)
        {
            Collect(body, sites, kept);
        }
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var (callee, callers) in sites.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            if (callers.Count < 2 || callers.Count > MaximumCallSites || kept.Contains(callee) ||
                !byName.TryGetValue(callee, out var body) || body.Method.KnownArguments is not null ||
                body.Method.Definition.IsNoInlining ||
                boundary.Contains(body.Method.Definition.Key) ||
                (long)(callers.Count - 1) * body.Body.NonNopInstructionCount > MaximumGrowth ||
                MakesCalls(body.Body) || !LoopSpans.Of(body.Body).IsEmpty)
            {
                continue;
            }
            foreach (var caller in callers)
            {
                if (_choices.Choose(caller, callee))
                {
                    // A caller of two chosen callees is listed once; both copies are the same body.
                    result[caller] = byName[caller].Body with { OptimizesAgain = true };
                }
            }
        }
        return result.ToImmutable();
    }

    // Counts the body's direct calls outside its loops, and keeps every other method it names.
    private static void Collect(ManagedMethodBody body, Dictionary<string, List<string>> sites, HashSet<string> kept)
    {
        var caller = body.Method.CanonicalName;
        var instructions = body.Body.Instructions;
        var inLoop = InLoop(body.Body);
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is not CilOperand.MethodInstance { Value: var callee }) continue;
            var name = callee.CanonicalName;
            if (instructions[index].Operation is CilOperation.Call or CilOperation.CallVirtual &&
                !callee.Definition.IsVirtual && !inLoop[index] && !string.Equals(name, caller, StringComparison.Ordinal) &&
                !(index > 0 && (instructions[index - 1].Operation == CilOperation.Constrained ||
                    RuntimeAsync.RuntimeAsyncVirtualRequest.Is(instructions[index - 1]))))
            {
                if (!sites.TryGetValue(name, out var callers)) sites.Add(name, callers = []);
                callers.Add(caller);
            }
            else
            {
                kept.Add(name);
            }
        }
    }

    // Whether each instruction is inside a span a backward branch closes (LoopSpans), from one pass over the body.
    private static bool[] InLoop(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var depth = new int[instructions.Length + 1];
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is not CilOperand.BranchTarget target || target.Offset > instructions[index].Offset)
            {
                continue;
            }
            depth[IndexAt(instructions, target.Offset)]++;
            depth[index + 1]--;
        }
        var inLoop = new bool[instructions.Length];
        for (int index = 0, open = 0; index < instructions.Length; index++)
        {
            open += depth[index];
            inLoop[index] = open > 0;
        }
        return inLoop;
    }

    // The index of the first instruction at or past the offset; instructions are in offset order.
    private static int IndexAt(ImmutableArray<CilInstruction> instructions, int offset)
    {
        int low = 0, high = instructions.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (instructions[middle].Offset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    // Whether the body makes a call the compiler emits as one, or calls through a pointer.
    private bool MakesCalls(CilMethodBody body) =>
        body.Instructions.Any(instruction => instruction.Operation switch
        {
            CilOperation.CallIndirect => true,
            CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject or CilOperation.LoadFunction or
                CilOperation.LoadVirtualFunction => instruction.Operand is not CilOperand.MethodInstance { Value: var method } ||
                    !_handledCalls.Handles(method),
            _ => false,
        });
}
