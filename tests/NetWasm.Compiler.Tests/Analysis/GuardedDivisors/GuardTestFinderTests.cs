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

// The blocks whose only way in is a test's non-zero edge, by the slot the test found non-zero, where none of the blocks they
// dominate stores to that slot.
public sealed class GuardTestFinderTests
{
    private readonly GuardTestFinder _finder = new(new SlotAccessReader());

    // In Guarded, block 1 (2 to 5) is placed at 2 and ends there, and block 2 at 1.
    [Fact]
    public void ABrfalseTestsItsFallThrough() =>
        Assert.Equal(new Dictionary<int, Slot> { [1] = (true, 0) }, Tests(Guarded, []));

    [Fact]
    public void ABrtrueTestsItsTarget() =>
        Assert.Equal(new Dictionary<int, Slot> { [2] = (true, 0) },
            Tests([Argument(0), Branch(CilOperation.BranchIfTrue, 4), Constant(0), I(CilOperation.Return), Argument(1), I(CilOperation.Return)], []));

    [Fact]
    public void ALocalIsTestedLikeAnArgument() =>
        Assert.Equal(new Dictionary<int, Slot> { [1] = (false, 0) },
            Tests([Local(0), Branch(CilOperation.BranchIfFalse, 4), Constant(1), I(CilOperation.Return), Constant(0), I(CilOperation.Return)], []));

    [Fact]
    public void ABranchOnAnythingButALoadedSlotIsNoTest()
    {
        Assert.Empty(Tests([Constant(1), Branch(CilOperation.BranchIfTrue, 4), Constant(0), I(CilOperation.Return), Constant(1), I(CilOperation.Return)], []));
        Assert.Empty(Tests([I(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), Branch(CilOperation.BranchIfTrue, 4), Constant(0),
            I(CilOperation.Return), Constant(1), I(CilOperation.Return)], []));
    }

    [Fact]
    public void AnyOtherEndOfABlockIsNoTest() =>
        Assert.Empty(Tests([Argument(0), Branch(CilOperation.Branch, 2), Argument(0), I(CilOperation.Return)], []));

    [Fact]
    public void ABlockOfOneInstructionIsNoTest() =>
        Assert.Equal(new Dictionary<int, Slot> { [1] = (true, 0) },
            Tests([Argument(0), Branch(CilOperation.BranchIfFalse, 3), Branch(CilOperation.BranchIfTrue, 4), Constant(0), I(CilOperation.Return)], []));

    [Fact]
    public void ABranchToTheNextInstructionIsNoTest() =>
        Assert.Empty(Tests([Argument(0), Branch(CilOperation.BranchIfFalse, 2), Argument(1), I(CilOperation.Return)], []));

    // Another block jumps into the one the test would find non-zero, and the one it reaches has the test as its only way in.
    [Fact]
    public void AnEdgeWithAnotherWayInIsNoTest() =>
        Assert.Equal(new Dictionary<int, Slot> { [2] = (true, 0) }, Tests([Argument(1), Branch(CilOperation.BranchIfTrue, 5), Argument(0),
            Branch(CilOperation.BranchIfFalse, 9), I(CilOperation.Nop), Argument(1), Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
            Constant(0), I(CilOperation.Return)], []));

    [Fact]
    public void ATestWhoseNonZeroEdgeEntersTheMethodIsNoTest() =>
        Assert.Empty(Tests([Argument(0), Branch(CilOperation.BranchIfTrue, 0), Constant(0), I(CilOperation.Return)], []));

    [Fact]
    public void ASlotThatNothingStoresOrWhoseOtherSlotIsStoredIsTested() =>
        Assert.Equal(new Dictionary<int, Slot> { [1] = (true, 0) }, Tests(Guarded, new() { [(true, 1)] = [2] }));

    [Theory]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { 1 })]
    [InlineData(new[] { 3 })]
    [InlineData(new[] { 0, 3 })]
    public void AStoreOutsideTheNonZeroBlocksSubtreeLeavesTheSlotTested(int[] places) =>
        Assert.Equal(new Dictionary<int, Slot> { [1] = (true, 0) }, Tests(Guarded, new() { [(true, 0)] = [.. places] }));

    [Theory]
    [InlineData(new[] { 2 })]
    [InlineData(new[] { 1, 2 })]
    [InlineData(new[] { 0, 2, 3 })]
    public void AStoreInsideTheNonZeroBlocksSubtreeRulesTheSlotOut(int[] places) =>
        Assert.Empty(Tests(Guarded, new() { [(true, 0)] = [.. places] }));

    [Fact]
    public void ASlotAStoreOrAnAddressRulesOutEverywhereIsNeverTested() =>
        Assert.Empty(Tests(Guarded, new() { [(true, 0)] = null }));

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var graph = Graph(Guarded);
        var tree = Tree(graph);
        var numbering = Numbering(graph);
        var stores = new Dictionary<Slot, List<int>?>();

        Assert.Throws<ArgumentNullException>(() => new GuardTestFinder(null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, tree, numbering, stores));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(graph, null!, numbering, stores));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(graph, tree, null!, stores));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(graph, tree, numbering, null!));
    }

    private Dictionary<int, Slot> Tests(Code[] code, Dictionary<Slot, List<int>?> stores)
    {
        var graph = Graph(code);
        return _finder.Find(graph, Tree(graph), Numbering(graph), stores);
    }
}
