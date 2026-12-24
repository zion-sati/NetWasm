// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// Only a body that addresses a static's initial data has an address whose room an offset can stay within, so the ranges
// are found for those bodies alone. An int offset's range is the call's; a native one is read before the conversion in
// the same block that made it, which must fit an int32, since a wider value would truncate.
internal sealed class AddressOffsetRangeFinder(
    IStaticDataRoomReader rooms, IIntrinsicCallReader intrinsicCalls, IIntegerRangeAnalysis ranges) : IAddressOffsetRangeFinder
{
    private readonly IStaticDataRoomReader _rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ??
        throw new ArgumentNullException(nameof(intrinsicCalls));
    private readonly IIntegerRangeAnalysis _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public IReadOnlyDictionary<int, Int128> Find(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var offsets = new Dictionary<int, Int128>();
        if (!instructions.Any(instruction => _rooms.Read(instruction) is not null)) return offsets;
        var starts = controlFlow.Graph.Blocks.Select(static block => block.StartOffset).ToHashSet();
        var calls = new List<(int Index, int Read, Int128 Size)>();
        for (var index = 1; index < instructions.Length; index++)
        {
            if (_intrinsicCalls.Read(instructions[index]) is not var (callee, intrinsic) ||
                callee.Signature.ParameterTypes is not [CliValueKind.ManagedAddress, var kind])
            {
                continue;
            }
            int? size = intrinsic switch
            {
                RuntimeIntrinsic.UnsafeAdd when callee.MethodArguments is [var element] => KnownSizeRewriter.Size(element),
                RuntimeIntrinsic.UnsafeAddByteOffset => 1,
                _ => null,
            };
            var read = kind == CliValueKind.I4 ? index
                : instructions[index - 1].Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt &&
                    !starts.Contains(instructions[index].Offset) ? index - 1
                : -1;
            if (size is { } known && read >= 0) calls.Add((index, read, known));
        }
        if (calls.Count == 0) return offsets;
        var stacks = _ranges.StacksAt(controlFlow, calls.Select(call => instructions[call.Read].Offset).ToHashSet());
        foreach (var (index, read, size) in calls)
        {
            if (stacks.TryGetValue(instructions[read].Offset, out var stack) && stack is [.., { } range] &&
                range.Within(new IntegerRange(0, int.MaxValue)))
            {
                offsets[instructions[index].Offset] = range.High * size;
            }
        }
        return offsets;
    }
}
