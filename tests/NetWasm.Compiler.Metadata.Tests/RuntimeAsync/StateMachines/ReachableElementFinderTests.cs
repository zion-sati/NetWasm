// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class ReachableElementFinderTests
{
    private static string[] Reached(ImmutableArray<CilInstruction> code, params CilExceptionRegion[] regions)
    {
        var draft = CilBodyDrafts.Read(Body(code, regions)).Draft;
        var reached = new ReachableElementFinder().Find(draft.Elements, draft.Regions);
        Assert.Equal(code.Length + 1, reached.OfType<CilBodyElement.Mark>().Count());
        return [.. reached.Where(element => element is not CilBodyElement.Mark).Select(element => $"{element.Source}")];
    }

    // A conditional branch goes both ways, and round a loop once.
    [Fact]
    public void ControlFollowsBranchesAndTheNextInstruction() =>
        Assert.Equal(["0", "1", "2", "4"], Reached(Code((CilOperation.LoadArgument, Slot(0)), (CilOperation.BranchIfTrue, To(0)),
            (CilOperation.Branch, To(4)), (CilOperation.Nop, None), (CilOperation.Return, None))));

    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    public void NothingFollowsAnInstructionThatEndsControl(CilOperation last) =>
        Assert.Equal(["0", "1"], Reached(Code((CilOperation.Nop, None), (last, None), (CilOperation.Nop, None))));

    // A leave goes only to its target; a filter and its handler are reached without a branch.
    [Fact]
    public void HandlersAndFiltersAreReached() =>
        Assert.Equal(["0", "1", "2", "4", "5"], Reached(Code((CilOperation.Leave, To(5)), (CilOperation.EndFilter, None),
            (CilOperation.EndFinally, None), (CilOperation.Nop, None), (CilOperation.EndFinally, None), (CilOperation.Return, None)),
            Region(CilExceptionRegionKind.Filter, 0, 1, 2, 1, filter: 1), Region(CilExceptionRegionKind.Finally, 0, 1, 4, 1)));

    [Fact]
    public void ControlMayRunOffTheEnd() => Assert.Equal(["0"], Reached(Code((CilOperation.Nop, None))));

    [Fact]
    public void ElementsAreRequired() =>
        Assert.Throws<ArgumentNullException>("elements", () => new ReachableElementFinder().Find(null!, []));
}
