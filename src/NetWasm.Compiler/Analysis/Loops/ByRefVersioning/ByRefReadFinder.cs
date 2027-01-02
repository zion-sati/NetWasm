// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class ByRefReadFinder(IRuntimeIntrinsicRegistry intrinsics, IStoreBypassDecider bypasses) : IByRefReadFinder
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IStoreBypassDecider _bypasses = bypasses ?? throw new ArgumentNullException(nameof(bypasses));

    // Unsafe.Add of the counter plus a constant to a reference the loop does not write, in the region where the reads see
    // the range the condition proves (before a rising counter's update, after a falling one's), which no branch enters
    // part way through or between the call and what reads its result. The index may also be a copy of the counter plus a
    // constant, as an inlined indexer keeps `values[i + 1]`'s index in its parameter's local: one the loop stores once,
    // in that region, before the read on every path to it.
    public List<ByRefRead> Find(
        CilMethodBody body,
        ByRefLoopCondition range,
        List<(bool Argument, int Index)> stores,
        HashSet<(bool Argument, int Index)> addressed,
        HashSet<int> targets,
        (int Target, int Source)[] branches)
    {
        var instructions = body.Instructions;
        var sequence = new InstructionSequence(instructions);
        var (counter, head, update) = (range.Counter, range.ReadsFrom, range.ReadsTo);
        var written = stores.ToHashSet();
        var kind = body.Locals[counter];
        // Locals stored once in the loop, in the reads' region, as the counter plus a constant: where and what offset.
        var copies = new Dictionary<int, (int Store, int Offset)>();
        // Locals stored once in the loop, in the reads' region, from an int32 constant: where and what constant.
        var constants = new Dictionary<int, (int Store, int Value)>();
        foreach (var group in stores.Where(static store => !store.Argument).GroupBy(static store => store.Index))
        {
            if (group.Count() != 1 || group.Key == counter || addressed.Contains((false, group.Key)) || body.Locals[group.Key] != kind) continue;
            for (var store = head; store < update; store++)
            {
                if (instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } ||
                    local != group.Key)
                {
                    continue;
                }
                var value = sequence.Previous(store, head);
                if (body.Locals[local] == CliValueKind.I4 && value >= head && !targets.Contains(instructions[store].Offset) &&
                    instructions[value] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var fixedValue } })
                {
                    constants[local] = (store, fixedValue);
                }
                if (Index(instructions, sequence.Previous(store, head), head, counter, kind) is var (start, copied) &&
                    !Enumerable.Range(start + 1, store - start).Any(next => targets.Contains(instructions[next].Offset)))
                {
                    copies[local] = (store, copied);
                }
                break;
            }
        }
        var reads = new List<ByRefRead>();
        for (var add = head + 2; add < update; add++)
        {
            if (ByRefInstructions.Intrinsic(_intrinsics, instructions[add]) != RuntimeIntrinsic.UnsafeAdd)
            {
                continue;
            }
            // Unsafe.Add<T>(source, elementOffset): every overload's offset is an int or a native int, and the pointer
            // overload's source is no reference.
            var parameters = ByRefInstructions.Method(instructions[add]).Signature.ParameterTypes;
            var offset = parameters[1];
            if (parameters[0] != CliValueKind.ManagedAddress || targets.Contains(instructions[add + 1].Offset) ||
                // Marked already: a version of a loop around this one, or a vector loop ahead of it, tested the address.
                ByRefInstructions.Intrinsic(_intrinsics, instructions[add + 1]) == RuntimeIntrinsic.NonZeroAddress)
            {
                continue;
            }
            int? conversion = sequence.Previous(add, head) is var before && before >= head &&
                instructions[before].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt
                ? before
                : null;
            var end = sequence.Previous(conversion ?? add, head);
            var parsed = Index(instructions, end, head, counter, kind);
            if (parsed is null && end >= head &&
                instructions[end] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var copy } } &&
                copies.TryGetValue(copy, out var source) && source.Store < end && !_bypasses.Decide(branches, source.Store, end))
            {
                parsed = (end, source.Offset);
            }
            // An index that is an int32 constant reads one element wherever the counter is.
            var constant = parsed is not null || end < head ? null : instructions[end] switch
            {
                { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var k } } => k,
                { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                    when constants.TryGetValue(local, out var stored) && stored.Store < end && !_bypasses.Decide(branches, stored.Store, end) =>
                    stored.Value,
                _ => (int?)null,
            };
            if (constant is { } fixedIndex) parsed = (end, fixedIndex);
            if (parsed is not var (index, step) ||
                (constant is null ? kind : CliValueKind.I4, conversion is null, offset) is not ((CliValueKind.I4, true, CliValueKind.I4) or
                    (CliValueKind.I4, false, CliValueKind.NativeInt) or (CliValueKind.NativeInt, true, CliValueKind.NativeInt)))
            {
                continue;
            }
            // The reference pushed before the index; one before the loop's start is the jump into it, no variable.
            var reference = sequence.Previous(index, head);
            if (ByRefInstructions.Key(instructions[reference]) is not { } variable ||
                written.Contains(variable) || addressed.Contains(variable) ||
                !IsReference(body, variable) ||
                Enumerable.Range(reference + 1, add - reference).Any(next => targets.Contains(instructions[next].Offset)))
            {
                continue;
            }
            reads.Add(new(reference, add, conversion, step, constant is not null));
        }
        // Constant reads ride along with the counter's: a loop that reads only fixed elements keeps its checks.
        return reads.Any(static read => !read.Constant) ? reads : [];
    }

    // The counter, or the counter plus or minus a constant k (as the native int k for a native counter), ending at end:
    // its first instruction and the offset; null otherwise.
    private static (int Start, int Offset)? Index(
        ImmutableArray<CilInstruction> instructions, int end, int head, int counter, CliValueKind kind)
    {
        var sequence = new InstructionSequence(instructions);
        // An end before head is head - 1, the jump into the loop, which neither form matches.
        if (instructions[end] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } })
        {
            return local == counter ? (end, 0) : null;
        }
        if (instructions[end].Operation is not (CilOperation.Add or CilOperation.Subtract)) return null;
        var constant = sequence.Previous(end, head);
        if (kind == CliValueKind.NativeInt && constant >= head && instructions[constant].Operation == CilOperation.ConvertNativeInt)
        {
            constant = sequence.Previous(constant, head);
        }
        var load = sequence.Previous(constant, head);
        return load >= head &&
            instructions[constant] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > int.MinValue and var k } } &&
            instructions[load] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } && read == counter
            ? (load, instructions[end].Operation == CilOperation.Add ? k : -k)
            : null;
    }

    private static bool IsReference(CilMethodBody body, (bool Argument, int Index) variable)
    {
        if (!variable.Argument) return body.Locals[variable.Index] == CliValueKind.ManagedAddress;
        var parameter = body.Method.IsStatic ? variable.Index : variable.Index - 1;
        return parameter >= 0 && body.Method.Signature.ParameterTypes[parameter] == CliValueKind.ManagedAddress;
    }
}
