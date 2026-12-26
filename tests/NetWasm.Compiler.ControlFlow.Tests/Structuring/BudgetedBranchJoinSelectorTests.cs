// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

public sealed class BudgetedBranchJoinSelectorTests
{
    [Fact]
    public void CopiesUntilTheyAddUpToTheMethodsBlocksAndSelectsWithoutCopiesFromThere()
    {
        var state = State();
        Assert.Equal(3, state.Graph.ReachableBlocks.Count);
        var two = new Selector(1, 2);
        var none = new Selector();
        var one = new Selector(1);
        var request = Request(state);

        Assert.Same(two.Selection, new BudgetedBranchJoinSelector(two, none).Select(request));
        // Two more would make four of three blocks. A selection that copies less still fits after one that did not.
        Assert.Same(none.Selection, new BudgetedBranchJoinSelector(two, none).Select(request));
        Assert.Equal(2, state.CopiedBlocks);
        Assert.Same(one.Selection, new BudgetedBranchJoinSelector(one, none).Select(request));
        Assert.Equal(3, state.CopiedBlocks);
        Assert.Same(none.Selection, new BudgetedBranchJoinSelector(one, none).Select(request));

        Assert.All(none.Requests, asked => Assert.Same(request, asked));
        Assert.Equal(2, none.Requests.Count);
    }

    [Fact]
    public void ASelectionWithoutCopiesStandsWhenNoneAreLeft()
    {
        var state = State();
        state.CopiedBlocks = state.Graph.ReachableBlocks.Count;
        var copying = new Selector();
        var copyless = new Selector();

        Assert.Same(copying.Selection, new BudgetedBranchJoinSelector(copying, copyless).Select(Request(state)));

        Assert.Empty(copyless.Requests);
        Assert.Equal(3, state.CopiedBlocks);
    }

    [Fact]
    public void MissingArgumentsAreRejected()
    {
        Assert.Equal("copying", Assert.Throws<ArgumentNullException>(() => new BudgetedBranchJoinSelector(null!, new Selector())).ParamName);
        Assert.Equal("copyless", Assert.Throws<ArgumentNullException>(() => new BudgetedBranchJoinSelector(new Selector(), null!)).ParamName);
        Assert.Throws<ArgumentNullException>(() => new BudgetedBranchJoinSelector(new Selector(), new Selector()).Select(null!));
    }

    private static ControlFlowStructuringState State() => new(Validate(Body(CliValueKind.Void, 1, [],
        I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
        I(2, CilOperation.Return),
        I(3, CilOperation.Return))));

    private static BranchJoinSelectionRequest Request(ControlFlowStructuringState state) =>
        new(state, 1, 2, null, state.Graph.ReachableBlocks, null, null);

    private sealed class Selector(params int[] copied) : IBranchJoinSelector
    {
        public List<BranchJoinSelectionRequest> Requests { get; } = [];

        public BranchJoinSelection Selection { get; } = new(null, [], [], [.. copied]);

        public BranchJoinSelection Select(BranchJoinSelectionRequest request)
        {
            Requests.Add(request);
            return Selection;
        }
    }
}
