// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class EntryOriginMergerTests
{
    private static readonly ImmutableArray<CliValueKind> OneReference = [CliValueKind.ManagedReference];
    private static readonly ReceiverOrigin Constructed = ReceiverOrigin.Constructed;
    private static readonly ReceiverOrigin This = ReceiverOrigin.This;
    private static readonly ReceiverOrigin Unknown = ReceiverOrigin.Unknown;

    // Two arms (offsets 2 and 4) that join at offset 5.
    private static List<ReceiverOrigin> Join(Dictionary<int, List<ReceiverOrigin>> byOffset, ImmutableArray<CliValueKind>? stack)
    {
        var graph = Graph([
            (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            (CilOperation.LoadNull, null), (CilOperation.Branch, new CilOperand.BranchTarget(5)),
            (CilOperation.LoadNull, null), (CilOperation.Return, null)]);
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>();
        if (stack is { } entry) stacks[5] = entry;
        return new EntryOriginMerger().Merge(Validated(graph, stacks), graph.GetBlock(BlockAt(graph, 5)),
            byOffset.ToDictionary(pair => BlockAt(graph, pair.Key), pair => pair.Value));
    }

    [Fact]
    public void KeepsWhatEveryPredecessorAgreesOn()
    {
        Assert.Equal([Constructed], Join(new() { [2] = [Constructed], [4] = [Constructed] }, OneReference));
        Assert.Equal([Unknown], Join(new() { [2] = [Constructed], [4] = [This] }, OneReference));
    }

    [Fact]
    public void StartsUnknownWhereAPredecessorIsUnvisitedOrLeftAnotherDepth()
    {
        Assert.Equal([Unknown], Join(new() { [2] = [Constructed] }, OneReference));
        Assert.Equal([Unknown], Join(new() { [2] = [Constructed], [4] = [Constructed, Unknown] }, OneReference));
    }

    [Fact]
    public void StartsEmptyWithoutAStack()
    {
        Assert.Empty(Join([], null));
        Assert.Empty(Join([], ImmutableArray<CliValueKind>.Empty));
    }

    [Fact]
    public void IgnoresPredecessorsNothingReaches()
    {
        var graph = Graph([(CilOperation.Branch, new CilOperand.BranchTarget(2)), (CilOperation.Branch, new CilOperand.BranchTarget(2)),
            (CilOperation.Return, null)]);

        var origins = new EntryOriginMerger().Merge(Validated(graph, new() { [2] = OneReference }), graph.GetBlock(BlockAt(graph, 2)),
            new Dictionary<int, List<ReceiverOrigin>> { [BlockAt(graph, 0)] = [Constructed] });

        Assert.Equal([Constructed], origins);
    }

    [Fact]
    public void StartsAHandlerUnknown()
    {
        var graph = Graph([(CilOperation.Nop, null), (CilOperation.Leave, new CilOperand.BranchTarget(4)),
            (CilOperation.Pop, null), (CilOperation.Leave, new CilOperand.BranchTarget(4)), (CilOperation.Return, null)],
            new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 2, new EntityKey(Assembly, 0x01000001), null));

        var origins = new EntryOriginMerger().Merge(Validated(graph, new() { [2] = OneReference }), graph.GetBlock(BlockAt(graph, 2)),
            new Dictionary<int, List<ReceiverOrigin>>());

        Assert.Equal([Unknown], origins);
    }
}
