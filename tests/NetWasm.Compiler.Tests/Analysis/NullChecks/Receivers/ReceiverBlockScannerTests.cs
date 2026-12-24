// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class ReceiverBlockScannerTests
{
    private const CliValueKind Reference = CliValueKind.ManagedReference;
    private static readonly ReceiverOrigin Loaded = new(ReceiverOriginKind.Loaded, (false, 2), 5);

    private static ReceiverScan NewScan(bool thisHolds) =>
        new(new ReceiverSlotUses(new HashSet<Slot>(), new Dictionary<Slot, int>(), thisHolds), ImmutableHashSet.CreateBuilder<int>(),
            [], [], []);

    // One instruction that accesses the object on top, over a block that starts with `top`.
    private static ReceiverScan Access(ReceiverOrigin top, bool thisHolds = true, CliValueKind kind = Reference, int depth = 1)
    {
        var graph = Graph([(CilOperation.LoadField, null), (CilOperation.Return, null)]);
        var scan = NewScan(thisHolds);
        new ReceiverBlockScanner(new Entries(top), new Depths(depth), new Transfer())
            .Scan(Validated(graph, new() { [0] = [kind], [1] = [kind] }), graph.Entry, scan);
        return scan;
    }

    [Fact]
    public void ProvesAConstructedObjectAndAHeldThis()
    {
        Assert.Equal([0], Access(ReceiverOrigin.Constructed).Proven);
        Assert.Equal([0], Access(ReceiverOrigin.This).Proven);
        Assert.Empty(Access(ReceiverOrigin.This, thisHolds: false).Proven);
        Assert.Empty(Access(ReceiverOrigin.Unknown).Proven);
    }

    [Fact]
    public void LeavesALoadedObjectToTheDominatingStore() =>
        Assert.Equal([new UnprovenReceiver(5, 0, (false, 2))], Access(Loaded).Unproven);

    [Fact]
    public void AccessesNothingWithoutAnObjectReference()
    {
        Assert.Empty(Access(ReceiverOrigin.Constructed, kind: CliValueKind.ManagedAddress).Proven);
        Assert.Empty(Access(ReceiverOrigin.Constructed, depth: 0).Proven);
    }

    [Fact]
    public void ForgetsAtAnInstructionWithoutAStackAndRestartsAtAnotherDepth()
    {
        var graph = Graph([(CilOperation.Nop, null), (CilOperation.LoadField, null), (CilOperation.Return, null)]);
        var scan = NewScan(true);
        var transfer = new Transfer();

        new ReceiverBlockScanner(new Entries(ReceiverOrigin.Constructed), new Depths(1), transfer)
            .Scan(Validated(graph, new() { [1] = [Reference, Reference], [2] = [] }), graph.Entry, scan);

        Assert.Empty(scan.Proven);
        Assert.Equal([1, 2], transfer.Offsets);
        Assert.Empty(scan.Exits[graph.Entry.Index]);
    }

    [Theory]
    [InlineData(CilOperation.Branch, 3)]
    [InlineData(CilOperation.BranchIfTrue, 2)]
    [InlineData(CilOperation.BranchIfFalse, 2)]
    [InlineData(CilOperation.BranchIfEqual, 1)]
    [InlineData(CilOperation.BranchIfNotEqual, 1)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 1)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 1)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 1)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 1)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 1)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 1)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 1)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 1)]
    public void LeavesWhatLiesBeneathABranchsOperands(CilOperation branch, int left)
    {
        var graph = Graph([(branch, new CilOperand.BranchTarget(2)), (CilOperation.Return, null), (CilOperation.Return, null)]);
        var scan = NewScan(true);

        new ReceiverBlockScanner(new Entries(ReceiverOrigin.Unknown), new Depths(0), new Transfer())
            .Scan(Validated(graph, new() { [0] = [Reference, Reference, Reference] }), graph.Entry, scan);

        Assert.Equal(left, scan.Exits[graph.Entry.Index].Count);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ReceiverBlockScanner(null!, new Depths(0), new Transfer()));
        Assert.Throws<ArgumentNullException>(() => new ReceiverBlockScanner(new Entries(default), null!, new Transfer()));
        Assert.Throws<ArgumentNullException>(() => new ReceiverBlockScanner(new Entries(default), new Depths(0), null!));
    }

    private sealed class Entries(ReceiverOrigin top) : IEntryOriginMerger
    {
        public List<ReceiverOrigin> Merge(ValidatedControlFlowGraph controlFlow, BasicBlock block,
            IReadOnlyDictionary<int, List<ReceiverOrigin>> exits) => [top];
    }

    private sealed class Depths(int depth) : IReceiverDepthReader
    {
        public int Read(CilInstruction instruction) => instruction.Operation == CilOperation.LoadField ? depth : 0;
    }

    private sealed class Transfer : IOriginTransfer
    {
        public List<int> Offsets { get; } = [];

        public void Apply(CilInstruction instruction, BlockOrigins state, ReceiverSlotUses slots,
            IDictionary<Slot, int> constructedStores) => Offsets.Add(instruction.Offset);
    }
}
