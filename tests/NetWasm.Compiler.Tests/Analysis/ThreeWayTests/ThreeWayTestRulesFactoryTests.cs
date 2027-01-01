// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

// Together the rules leave no test of a comparison's result, only of the keys.
public sealed class ThreeWayTestRulesFactoryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AComparisonBySeveralKeysTestsTheKeys(bool secondKeyIsCompared)
    {
        var code = new IntegerCode().Compare(0, 1).Store(0).Load(0);
        code = secondKeyIsCompared
            ? code.Go(CilOperation.BranchIfTrue, "decided").Compare(1, 2).Go(CilOperation.Branch, "test").Label("decided").Load(0).Label("test")
            : code.Arg(2).Arg(1).Op(CilOperation.Subtract).Load(0).Op(CilOperation.Select);
        var body = code.Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
        var rules = ThreeWayTestRulesFactory.Create(SeveralKeys.Graphs, SeveralKeys.Stacks, new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            [new SelectChainComparisonReader()], new IntegerComparisonOperationDecider());

        var result = SeveralKeys.AssertEquivalent(rules, body);

        // The first key's comparison is still stored, which the rule for unread values takes away.
        Assert.Equal(2, result.Count(CilOperation.Select));
        Assert.Equal(0, result.Count(CilOperation.LoadLocal));
        Assert.Equal(1, result.Count(CilOperation.BranchIfNotEqual) + result.Count(CilOperation.BranchIfEqual));
        Assert.Equal(2, result.Count(CilOperation.BranchIfLessThanSigned));
    }
}
