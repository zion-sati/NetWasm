// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The loop a group's continuation goes on in.
public sealed class InternalLoopFinderTests
{
    private readonly ControlFlowStructuringState _state = State();
    private readonly ExceptionGroupSource _parent = Group(Finally(2, 4));
    private readonly ExceptionGroupSource _child = Group(Finally(3, 1));

    [Theory]
    [InlineData(8, true)] // the loop's exit
    [InlineData(7, true)] // in the loop
    [InlineData(9, false)]
    public void ATargetInTheLoopOrAtItsExitUsesIt(int target, bool found)
    {
        Add(Loop(header: 1, exit: 8, 2, 3, 4, 5, 6, 7));

        Assert.Equal(found ? 1 : null, Find(_parent, target)?.Header);
    }

    [Fact]
    public void TheSmallestLoopWins()
    {
        Add(Loop(header: 0, exit: 9, 1, 2, 3, 4, 5, 6, 7, 8));
        Add(Loop(header: 1, exit: 8, 2, 3, 4, 5, 6, 7));

        Assert.Equal(1, Find(_parent, 7)?.Header);
    }

    [Fact]
    public void ALoopThatDoesNotHoldTheGroupIsNoneOfItsOwn()
    {
        // One starts at the try, inside the protected code; the other does not hold it.
        Add(Loop(header: 2, exit: 8, 3));
        Add(Loop(header: 7, exit: 8, 6));

        Assert.Null(Find(_parent, 8));
    }

    [Fact]
    public void ALoopInTheTryWhoseWayOutComesBackToTheTryIsNotAroundIt()
    {
        Add(Loop(header: 0, exit: 9, 1, 2, 3, 4, 5, 6, 7, 8));
        Add(Loop(header: 3, exit: 8, 2, 4, 5, 6, 7));

        Assert.Equal(0, Find(_parent, 7)?.Header);
    }

    [Fact]
    public void ALoopWhoseHeaderADispatcherOwnsHasNoLabels()
    {
        Add(Loop(header: 0, exit: 9, 1, 2, 3, 4, 5, 6, 7, 8));
        Add(Loop(header: 1, exit: 8, 2, 3, 4, 5, 6, 7));
        _state.DispatchersByNode.Add(1, [1, 7]);

        Assert.Equal(0, Find(_parent, 7)?.Header);
    }

    // A continuation that stays in the parent's protected code (4) reaches only loops there; one that leaves it (7), or one
    // of a group in the parent's handler, reaches the loop around the parent.
    [Theory]
    [InlineData(4, true, 1, false)]
    [InlineData(4, true, 2, true)]
    [InlineData(7, true, 1, true)]
    [InlineData(1, true, 1, true)]
    [InlineData(4, false, 1, true)]
    public void AContinuationInsideTheParentUsesOnlyLoopsInside(int target, bool inTry, int header, bool found)
    {
        Add(Loop(header, exit: 8, 1, 2, 3, 4, 5, 6, 7));

        Assert.Equal(found, Find(_child, target, inTry) is not null);
    }

    private void Add(LoopRegion loop) => _state.LoopsByHeader.Add(loop.Header, loop);

    private LoopRegion? Find(ExceptionGroupSource group, int target, bool inTry = true) =>
        new InternalLoopFinder().Find(Inputs(Tree(_parent, (_child, Protected(_parent) with { Kind = inTry ? ExceptionScopeKind.Protected : ExceptionScopeKind.Handler })), _state), group, target);
}
