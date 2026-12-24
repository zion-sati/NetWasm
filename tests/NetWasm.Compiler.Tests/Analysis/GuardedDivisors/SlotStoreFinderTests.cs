// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// Where each argument or local is stored, as the numbered places of the blocks that store it: null where the address is
// taken or a handler stores it, absent where nothing stores it.
public sealed class SlotStoreFinderTests
{
    private readonly Handlers _handlers = new();

    // Block 0 (0 to 2) stores argument 0, block 1 (3 to 5) local 1, block 2 (6 to 8) argument 0 again.
    private static readonly Code[] ThreeBlocks =
    [
        Constant(0), Store(CilOperation.StoreArgument, 0), Branch(CilOperation.Branch, 3),
        Constant(1), Store(CilOperation.StoreLocal, 1), Branch(CilOperation.Branch, 6),
        Constant(2), Store(CilOperation.StoreArgument, 0), I(CilOperation.Return),
    ];

    private static readonly Dictionary<int, int> Places = new() { [0] = 7, [1] = 3, [2] = 5 };

    [Fact]
    public void AStoreIsListedAtItsBlocksPlaceInOrder()
    {
        var stores = Finder().Find(Graph(ThreeBlocks), Places);

        Assert.Equal(2, stores.Count);
        Assert.Equal([5, 7], stores[(true, 0)]);
        Assert.Equal([3], stores[(false, 1)]);
    }

    [Fact]
    public void AStoreInAHandlerBlockRulesItsSlotOut()
    {
        _handlers.Result = [1];

        var stores = Finder().Find(Graph(ThreeBlocks), Places);

        Assert.Equal([5, 7], stores[(true, 0)]);
        Assert.Null(stores[(false, 1)]);
    }

    [Fact]
    public void ATakenAddressRulesItsSlotOutBeforeOrAfterAStore()
    {
        var after = Finder().Find(Graph([Constant(0), Store(CilOperation.StoreLocal, 0), I(CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            I(CilOperation.Pop), I(CilOperation.Return)]), new Dictionary<int, int> { [0] = 0 });
        var before = Finder().Find(Graph([I(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), I(CilOperation.Pop), Constant(0),
            Store(CilOperation.StoreArgument, 0), I(CilOperation.Return)]), new Dictionary<int, int> { [0] = 0 });

        Assert.Null(Assert.Single(after).Value);
        Assert.Equal((false, 0), Assert.Single(after).Key);
        Assert.Null(Assert.Single(before).Value);
        Assert.Equal((true, 0), Assert.Single(before).Key);
    }

    [Fact]
    public void ALoadOrAnyOtherInstructionIsNoStore() =>
        Assert.Empty(Finder().Find(Graph([Argument(0), Local(0), I(CilOperation.Pop), I(CilOperation.Pop), Constant(0), I(CilOperation.Return)]),
            new Dictionary<int, int> { [0] = 0 }));

    [Fact]
    public void ABlockWithoutAPlaceIsNotLooked()
    {
        var stores = Finder().Find(Graph(ThreeBlocks), new Dictionary<int, int> { [0] = 7 });

        Assert.Equal([7], Assert.Single(stores).Value);
        Assert.Equal((true, 0), Assert.Single(stores).Key);
    }

    [Fact]
    public void AsksForTheHandlerBlocksOfTheGraph()
    {
        var graph = Graph(ThreeBlocks);

        Finder().Find(graph, Places);

        Assert.Same(graph, _handlers.Graph);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var graph = Graph(ThreeBlocks);

        Assert.Throws<ArgumentNullException>(() => new SlotStoreFinder(null!, _handlers));
        Assert.Throws<ArgumentNullException>(() => new SlotStoreFinder(new SlotAccessReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, Places));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(graph, null!));
    }

    private SlotStoreFinder Finder() => new(new SlotAccessReader(), _handlers);

    private sealed class Handlers : IHandlerBlockFinder
    {
        public HashSet<int> Result { get; set; } = [];

        public ControlFlowGraph? Graph { get; private set; }

        public HashSet<int> Find(ControlFlowGraph graph)
        {
            Graph = graph;
            return Result;
        }
    }
}
