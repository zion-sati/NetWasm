// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ManagedAggregateBlockExitTransferTests
{
    private readonly Recorder _recorder = new();
    private readonly IManagedAggregateBlockExitTransfer _exits;

    public ManagedAggregateBlockExitTransferTests()
    {
        _exits = Assert.IsAssignableFrom<IManagedAggregateBlockExitTransfer>(
            new ManagedAggregateBlockExitTransfer(_recorder));
    }

    [Fact]
    public void AnExitThatIsAnInstructionRecordsItsSafepointBeforeTheStackLeaves()
    {
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredBranchExit(3, new(1))),
            BlockMethods.Block(1, [I(4, CilOperation.Return)], new StructuredTerminalExit(I(4, CilOperation.Return))));
        var stack = Stack(1);
        var session = Session(method);

        _exits.Apply(method, method.Blocks[new(0)], stack, Locals(), session);

        Assert.Equal([3], _recorder.Offsets);
        Assert.Equal([1], _recorder.StackCounts);
    }

    [Fact]
    public void AnExitThatIsNotAnInstructionRecordsNoSafepoint()
    {
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(4, CilOperation.Return)], new StructuredTerminalExit(I(4, CilOperation.Return))));

        _exits.Apply(method, method.Blocks[new(0)], Stack(0), Locals(), Session(method));

        Assert.Empty(_recorder.Offsets);
    }

    [Fact]
    public void TheValuesTheSuccessorsDoNotTakeLeaveTheStackAndTheirStoragesAreRejected()
    {
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(4, CilOperation.Return)], new StructuredTerminalExit(I(4, CilOperation.Return))));
        var stack = Stack(2);
        var session = Session(method);

        _exits.Apply(method, method.Blocks[new(0)], stack, Locals(), session);

        Assert.Empty(stack);
        Assert.Equal([new ManagedAggregateStorageId(ManagedAggregateStorageKind.Local, 0),
            new(ManagedAggregateStorageKind.Local, 1)], session.Rejected.OrderBy(id => id.Index));
    }

    [Fact]
    public void ABlockWithoutSuccessorsConsumesTheWholeStack()
    {
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredFallthroughExit(null)));
        var stack = Stack(1);

        _exits.Apply(method, method.Blocks[new(0)], stack, Locals(), Session(method));

        Assert.Empty(stack);
    }

    [Fact]
    public void AStackShorterThanTheSuccessorEntryIsRejectedLoudly()
    {
        var entering = BlockMethods.Block(1, [I(4, CilOperation.Return)], new StructuredTerminalExit(I(4, CilOperation.Return))) with
        {
            EntryStack = [CliValueKind.I4, CliValueKind.I4],
        };
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredFallthroughExit(new(1))), entering);

        var error = Assert.Throws<InvalidOperationException>(() =>
            _exits.Apply(method, method.Blocks[new(0)], Stack(1), Locals(), Session(method)));

        Assert.Contains("invalid structured exit stack", error.Message);
    }

    [Fact]
    public void ARecorderIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateBlockExitTransfer(null!));
    }

    private static List<ManagedAggregateAddressOrigins> Stack(int count) =>
        [.. Enumerable.Range(0, count).Select(index => new ManagedAggregateAddressOrigins(
            false,
            [new ManagedAggregateAddressRecipe(
                new(ManagedAggregateStorageKind.Local, index), 0, CliTypeIdentity.FromStackKind(CliValueKind.I4))]))];

    private static ImmutableArray<ManagedAggregateAddressOrigins>.Builder Locals() =>
        ImmutableArray.CreateBuilder<ManagedAggregateAddressOrigins>();

    private static ManagedAggregateAnalysisSession Session(StructuredMethod method) => new(
        new(method, new(method.Header.Method.Key, [], []),
            Lookups.Of(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty), true),
        []);

    private sealed class Recorder : IManagedAggregateRootObligationRecorder
    {
        public List<int> Offsets { get; } = [];

        public List<int> StackCounts { get; } = [];

        public void Record(
            int instructionOffset,
            IReadOnlyList<ManagedAggregateAddressOrigins> stack,
            IReadOnlyList<ManagedAggregateAddressOrigins> locals,
            ManagedAggregateAnalysisSession session)
        {
            Offsets.Add(instructionOffset);
            StackCounts.Add(stack.Count);
        }
    }
}
