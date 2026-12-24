// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

internal static class SsaFixtures
{
    public static readonly ManagedAggregateStorageId Pair = new(ManagedAggregateStorageKind.Local, 0);
    public static readonly ManagedAggregateStorageId Other = new(ManagedAggregateStorageKind.Argument, 1);

    public static StructuredBlockId Id(int block) => new(block);

    public static ManagedAggregateSsaLane Lane(int byteOffset, ManagedAggregateStorageId? storage = null) =>
        new(storage ?? Pair, byteOffset);

    public static ManagedAggregateSsaValue Value(int id) => new(id);

    public static ManagedAggregateStorage Storage(ManagedAggregateStorageId id, int size = 8) =>
        new(id, CliTypeIdentity.Named(new AssemblyIdentity("Tests"), "Tests", "Pair", isValueType: true), size, Owned: true);

    public static ManagedAggregateLaneAccess Access(int offset, int byteOffset, bool writes, int block = 0,
        ManagedAggregateStorageId? storage = null) =>
        new(offset, Id(block), new(storage ?? Pair, byteOffset, CliTypeIdentity.Primitive("i4", CliValueKind.I4)),
            sizeof(int), CliValueKind.I4, writes);

    public static ManagedAggregateMaterialization Call(int offset, bool reload = false,
        ManagedAggregateStorageId? storage = null) => new(offset, storage ?? Pair, reload);

    public static ManagedAggregateValueAnalysis Analysis(IEnumerable<ManagedAggregateStorage> storages,
        IEnumerable<ManagedAggregateLaneAccess> accesses, IEnumerable<ManagedAggregateMaterialization> materializations) =>
        new(storages.ToImmutableDictionary(storage => storage.Id),
            accesses.ToImmutableDictionary(access => access.InstructionOffset), ImmutableDictionary<
                StructuredBlockId, ImmutableHashSet<ManagedAggregateStorageId>>.Empty, [], [.. materializations]);

    // A block of instructions at the offsets, leaving the way given.
    public static StructuredBlockDefinition Block(int id, int[] offsets, StructuredBlockExit exit) =>
        BlockMethods.Block(id, [.. offsets.Select(offset => I(offset, CilOperation.Nop))], exit);

    public static StructuredBlockExit Return(int offset) => new StructuredTerminalExit(I(offset, CilOperation.Return));

    public static StructuredBlockExit Either(int offset, int taken, int notTaken) => new StructuredConditionalExit(
        new(offset, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), Id(taken), Id(notTaken));

    // 0 branches to 1 and 2, which meet at 3.
    public static StructuredMethod Diamond() => BlockMethods.Of(
        Block(0, [0], Either(1, 1, 2)),
        Block(1, [2], new StructuredBranchExit(3, Id(3))),
        Block(2, [4], new StructuredFallthroughExit(Id(3))),
        Block(3, [6, 7], Return(8)));

    // 0 enters the loop at 1, which repeats or leaves to 2.
    public static StructuredMethod Loop() => BlockMethods.Of(
        Block(0, [0], new StructuredFallthroughExit(Id(1))),
        Block(1, [2, 3], Either(4, 1, 2)),
        Block(2, [5], Return(6)));

    public static AggregateSsaGraph Graph(StructuredMethod method) => new AggregateSsaGraphBuilder().Build(method);

    public static AggregateSsaInputs Inputs(IEnumerable<ManagedAggregateSsaLane> lanes,
        IEnumerable<ManagedAggregateLaneAccess>? accesses = null,
        IEnumerable<ManagedAggregateMaterialization>? materializations = null)
    {
        var ordered = lanes.ToImmutableArray();
        var calls = (materializations ?? []).ToImmutableArray();
        var byStorage = ordered.ToLookup(lane => lane.Storage);
        return new(ordered, byStorage, (accesses ?? []).ToImmutableDictionary(access => access.InstructionOffset),
            calls.GroupBy(call => call.InstructionOffset).ToImmutableDictionary(group => group.Key, group => group.ToImmutableArray()),
            calls.Where(call => call.ReloadAfter).GroupBy(call => call.InstructionOffset).ToImmutableDictionary(
                group => group.Key, group => group.SelectMany(call => byStorage[call.Storage]).ToImmutableArray()));
    }

    public static ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> State(params (int ByteOffset, int Value)[] lanes) =>
        lanes.ToImmutableDictionary(pair => Lane(pair.ByteOffset), pair => Value(pair.Value));

    public static ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>> States(params (int Block, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> State)[] blocks) =>
        blocks.ToImmutableDictionary(pair => Id(pair.Block), pair => pair.State);
}
