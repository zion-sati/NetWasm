// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ISelfTailCallLooper
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// A static method's call of itself in tail position (`call` of the same instance, then `ret`) becomes stores of the
// arguments to its parameters and a branch back to its first instruction, as .NET's JIT makes a recursive tail call a
// loop in an optimized build (fgMorphRecursiveFastTailCallIntoLoop). The method then takes one frame however deep the
// recursion goes: deep recursion completes and runaway recursion runs without end, where O0, as a Debug build, runs out
// of stack (optimization.md, "When levels behave differently").
//
// The values the call would pass are on the stack, already evaluated, so storing them from the last to the first cannot
// read a parameter an earlier store changed. An argument that is the unchanged parameter itself
// (UnchangedTailArgumentFinder) is popped rather than stored, so a parameter the loop never changes stays one the
// method never stores, which the proofs after this pass rely on. A nop at the start keeps the entry block free of
// predecessors, so facts that hold on entry (arguments no caller passes null) still hold there.
//
// Declined, as the JIT declines them or because the frame a loop reuses could be seen: a NoInlining, [Intrinsic] or
// synchronized method; a method whose calls the compiler replaces with an intrinsic (a hardware intrinsic stand-in such
// as PackedSimd.Min, whose body calls itself for the call to become the instruction: a loop would never reach it); a
// body that lets an address of a local or an argument escape (FrameAddressEscapeDetector: a reference into the frame
// would see the next iteration's values), allocates on the stack (each iteration would keep its block), has protected
// regions or pinned locals, or reads a local before writing it on some path from its start (UnwrittenLocalReadDetector:
// it would see the last iteration's value instead of zero); and a call that suspends, finds more than its arguments on
// the stack, or is passed a value whose stack kind is not its parameter's (the store would not convert it as the call
// does).
internal sealed class SelfTailCallLooper(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ICalledMethodResolver calledMethods,
    IFrameAddressEscapeDetector addresses,
    IUnwrittenLocalReadDetector unwrittenReads,
    IUnchangedTailArgumentFinder unchangedArguments,
    IRuntimeIntrinsicRegistry intrinsics,
    bool enabled) : ISelfTailCallLooper
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFrameAddressEscapeDetector _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IUnwrittenLocalReadDetector _unwrittenReads = unwrittenReads ?? throw new ArgumentNullException(nameof(unwrittenReads));
    private readonly IUnchangedTailArgumentFinder _unchangedArguments =
        unchangedArguments ?? throw new ArgumentNullException(nameof(unchangedArguments));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var definition = body.Method;
        if (!enabled || body.MethodInstance is not { } method || !definition.IsStatic || definition.IsNoInlining ||
            definition.IsIntrinsic || definition.IsSynchronized || !body.ExceptionRegions.IsEmpty || !body.PinnedLocals.IsEmpty ||
            _intrinsics.TryGetIntrinsic(definition.Key, out _))
        {
            return body;
        }
        var instructions = body.Instructions;
        var sites = new List<int>();
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operation == CilOperation.Call && !instruction.Suspends &&
                instructions[index + 1].Operation == CilOperation.Return &&
                _calledMethods.Resolve(instruction) is { } called && called.CanonicalName == method.CanonicalName)
            {
                sites.Add(index);
            }
        }
        if (sites.Count == 0 || instructions.Any(static instruction => instruction.Operation == CilOperation.LocalAllocate) ||
            _unwrittenReads.Detects(body))
        {
            return body;
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        if (_addresses.Detects(validated)) return body;
        var entryStacks = validated.InstructionEntryStacks;
        var parameters = method.Signature.ParameterTypes;
        var targets = instructions.Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>().Select(static target => target.Offset).ToHashSet();
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var looped = false;
        foreach (var site in sites)
        {
            // An unreachable call has no stack, and stores of values whose kinds are not the parameters' would not convert
            // them as the call does.
            if (!entryStacks.TryGetValue(instructions[site].Offset, out var stack) || !stack.SequenceEqual(parameters)) continue;
            var unchanged = _unchangedArguments.Find(instructions, entryStacks, targets, site, parameters.Length);
            var loop = new List<CilInstruction>(parameters.Length + 1);
            for (var argument = parameters.Length - 1; argument >= 0; argument--)
            {
                loop.Add(unchanged[argument]
                    ? new CilInstruction(0, 1, CilOperation.Pop, new CilOperand.None())
                    : new CilInstruction(0, 1, CilOperation.StoreArgument, new CilOperand.Index(argument)));
            }
            loop.Add(new CilInstruction(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(instructions[0].Offset)));
            replacements[site] = loop;
            // The return stays where a branch reaches it.
            if (!targets.Contains(instructions[site + 1].Offset)) replacements[site + 1] = [];
            looped = true;
        }
        return looped
            ? RenumberedInstructions.Splice(body, replacements, [new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None())])
            : body;
    }
}
