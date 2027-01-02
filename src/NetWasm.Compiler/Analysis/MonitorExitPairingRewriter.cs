// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// A Monitor.Exit that its caller's own entry of the same object provably precedes calls Monitor.ExitHeld, which finds
// its object entered. A program whose every exit is such a one, and which never calls Monitor.IsEntered, cannot observe
// which objects are entered (MonitorOwnershipFactProgramReducer). Two shapes are such exits:
// - A lock statement's, as C# lowers it. The try starts with `ldloc obj; ldloca taken; call Enter(object, ref bool)`
//   right after `ldc.i4.0; stloc taken`, and no branch enters past that reset. The finally is exactly
//   `ldloc taken; brfalse end; ldloc obj; call Exit; end: endfinally`, with nops before its end in a build without
//   optimization. Nothing in the try or in a filter stores either
//   local or takes its address, so whenever the entry succeeded the finally exits the object the try entered. Each
//   lock is judged by its own try and finally, not by every use of its locals, as C# reuses them in a later lock.
// - An Exit of an argument the method never stores or takes the address of, which Enter(object) of the same argument
//   precedes on every path, in a method without loops, as in SharedArrayPool's TryPush and TryPop. Counting entries
//   and exits along every path, an exit counts as held where every path has entered more often than it has exited.
//   An exception handler or filter starts with nothing held.
// It runs on the IL as C# wrote it, before any rule changes locals or leaves.
internal sealed class MonitorExitPairingRewriter(
    ICalledMethodResolver calledMethods,
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods =
        calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances =
        methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private MonitorMembers? _members;

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!instructions.Any(IsMonitorExit)) return body;
        var members = Members();
        var index = new Dictionary<int, int>(instructions.Length);
        for (var at = 0; at < instructions.Length; at++) index[instructions[at].Offset] = at;
        var targets = new HashSet<int>();
        foreach (var instruction in instructions)
        {
            if (Target(instruction) is { } target) targets.Add(target);
        }
        var held = new SortedSet<int>();
        LockStatementExits(body, members, index, targets, held);
        ArgumentExits(body, members, index, targets, held);
        if (held.Count == 0) return body;
        var builder = instructions.ToBuilder();
        var exitHeld = new CilOperand.MethodInstance(members.ExitHeld);
        foreach (var at in held) builder[at] = builder[at] with { Operand = exitHeld };
        return body with { Instructions = builder.ToImmutable() };
    }

    private void LockStatementExits(CilMethodBody body, MonitorMembers members, Dictionary<int, int> index,
        HashSet<int> targets, SortedSet<int> held)
    {
        var instructions = body.Instructions;
        foreach (var region in body.ExceptionRegions)
        {
            if (region.Kind != CilExceptionRegionKind.Finally ||
                !index.TryGetValue(region.HandlerOffset, out var handler) ||
                !index.TryGetValue(region.TryOffset, out var start) ||
                !index.TryGetValue(region.TryOffset + region.TryLength, out var end) ||
                handler + 4 >= instructions.Length || start < 2 || start + 2 >= end)
            {
                continue;
            }
            var last = handler + 4;
            while (last + 1 < instructions.Length && instructions[last].Operation == CilOperation.Nop) last++;
            if (instructions[handler] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var taken } } ||
                instructions[handler + 1] is not { Operation: CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var skip } } ||
                instructions[handler + 2] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var entered } } ||
                !Calls(instructions[handler + 3], members.Exit) ||
                instructions[last] is not { Operation: CilOperation.EndFinally } finish ||
                skip != finish.Offset ||
                finish.NextOffset != region.HandlerOffset + region.HandlerLength ||
                taken == entered)
            {
                continue;
            }
            if (!IsLocal(instructions[start], CilOperation.LoadLocal, entered) ||
                !IsLocal(instructions[start + 1], CilOperation.LoadLocalAddress, taken) ||
                !Calls(instructions[start + 2], members.EnterTaken) ||
                !IsLocal(instructions[start - 1], CilOperation.StoreLocal, taken) ||
                instructions[start - 2] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } })
            {
                continue;
            }
            // Control reaches the entry only through the reset, and each call takes the value loaded just before it.
            if (targets.Contains(instructions[start - 1].Offset) || targets.Contains(instructions[start].Offset) ||
                targets.Contains(instructions[start + 1].Offset) || targets.Contains(instructions[start + 2].Offset) ||
                targets.Contains(instructions[handler + 1].Offset) || targets.Contains(instructions[handler + 2].Offset) ||
                targets.Contains(instructions[handler + 3].Offset))
            {
                continue;
            }
            if (Changes(instructions, start + 3, end, taken, entered) || FiltersChange(body, index, taken, entered)) continue;
            held.Add(handler + 3);
        }
    }

    private static bool FiltersChange(CilMethodBody body, Dictionary<int, int> index, int taken, int entered)
    {
        foreach (var region in body.ExceptionRegions)
        {
            if (region.Kind != CilExceptionRegionKind.Filter) continue;
            if (region.FilterOffset is not { } filter || !index.TryGetValue(filter, out var start) ||
                !index.TryGetValue(region.HandlerOffset, out var end) ||
                Changes(body.Instructions, start, end, taken, entered))
            {
                return true;
            }
        }
        return false;
    }

    private static bool Changes(ImmutableArray<CilInstruction> instructions, int start, int end, int taken, int entered)
    {
        for (var at = start; at < end; at++)
        {
            if (instructions[at] is
                {
                    Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local }
                } && (local == taken || local == entered))
            {
                return true;
            }
        }
        return false;
    }

    private void ArgumentExits(CilMethodBody body, MonitorMembers members, Dictionary<int, int> index, HashSet<int> targets,
        SortedSet<int> held)
    {
        var instructions = body.Instructions;
        var changed = new HashSet<int>();
        for (var at = 0; at < instructions.Length; at++)
        {
            var instruction = instructions[at];
            if (Target(instruction) is { } target && (!index.TryGetValue(target, out var to) || to <= at)) return;
            if (instruction is
                {
                    Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
                    Operand: CilOperand.Index { Value: var argument }
                })
            {
                changed.Add(argument);
            }
        }
        var starts = new HashSet<int>();
        foreach (var region in body.ExceptionRegions)
        {
            starts.Add(region.HandlerOffset);
            if (region.FilterOffset is { } filter) starts.Add(filter);
        }
        // What every path into an instruction has held, by argument: the fewest along any branch or the fall-through.
        var branched = new Dictionary<int, ImmutableDictionary<int, int>>();
        ImmutableDictionary<int, int>? fallthrough = ImmutableDictionary<int, int>.Empty;
        for (var at = 0; at < instructions.Length; at++)
        {
            var instruction = instructions[at];
            var state = fallthrough;
            if (branched.Remove(at, out var incoming)) state = state is null ? incoming : Fewest(state, incoming);
            if (state is null || starts.Contains(instruction.Offset)) state = ImmutableDictionary<int, int>.Empty;
            if (at > 0 && !targets.Contains(instruction.Offset) &&
                instructions[at - 1] is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } &&
                !changed.Contains(argument))
            {
                var count = state.GetValueOrDefault(argument);
                if (Calls(instruction, members.Enter))
                {
                    state = state.SetItem(argument, count + 1);
                }
                else if (Calls(instruction, members.Exit) && count > 0)
                {
                    held.Add(at);
                    state = state.SetItem(argument, count - 1);
                }
            }
            if (Target(instruction) is { } target)
            {
                var to = index[target];
                branched[to] = branched.TryGetValue(to, out var other) ? Fewest(other, state) : state;
            }
            fallthrough = FallsThrough(instruction.Operation) ? state : null;
        }
    }

    private static ImmutableDictionary<int, int> Fewest(ImmutableDictionary<int, int> left, ImmutableDictionary<int, int> right)
    {
        var result = ImmutableDictionary<int, int>.Empty;
        foreach (var (argument, count) in left)
        {
            if (right.TryGetValue(argument, out var other) && Math.Min(count, other) > 0)
                result = result.SetItem(argument, Math.Min(count, other));
        }
        return result;
    }

    private static bool FallsThrough(CilOperation operation) => operation is not (CilOperation.Branch or
        CilOperation.Leave or CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
        CilOperation.EndFinally or CilOperation.EndFilter);

    private static int? Target(CilInstruction instruction) =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var offset } ? offset : null;

    private static bool IsLocal(CilInstruction instruction, CilOperation operation, int local) =>
        instruction.Operation == operation && instruction.Operand is CilOperand.Index { Value: var index } && index == local;

    private bool Calls(CilInstruction instruction, EntityKey method) =>
        instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } called &&
        called.Definition.Key == method;

    private bool IsMonitorExit(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is
        {
            Definition: { Name: "Exit", IsStatic: true } definition,
        } && _symbols.Format(definition.DeclaringType) == "System.Threading.Monitor";

    private MonitorMembers Members()
    {
        if (_members is not null) return _members;
        var monitor = _types.FindType("System.Threading.Monitor", "a lock statement").Methods.Select(_methods.GetMethod)
            .Where(method => method.IsStatic).ToArray();
        MethodDefinitionModel One(string name, int parameters)
        {
            var found = monitor.Where(method => method.Name == name && method.Signature.ParameterTypes.Length == parameters)
                .Take(2).ToArray();
            return found.Length == 1
                ? found[0]
                : throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract,
                    $"Monitor must define exactly one '{name}' of {parameters} parameter(s)"));
        }
        var exitHeld = One("ExitHeld", 1);
        return _members = new MonitorMembers(One("Exit", 1).Key, One("Enter", 1).Key, One("Enter", 2).Key,
            _methodInstances.ResolveMethodInstance(exitHeld.Key.Assembly, exitHeld.Key.MetadataToken,
                _symbols.Format(exitHeld), 0));
    }

    private sealed record MonitorMembers(EntityKey Exit, EntityKey Enter, EntityKey EnterTaken, MethodInstanceModel ExitHeld);
}
