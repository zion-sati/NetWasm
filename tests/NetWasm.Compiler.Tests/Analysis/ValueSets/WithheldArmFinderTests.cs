// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class WithheldArmFinderTests
{
    // Blocks 0 (tests the argument against 3), 1 (tests it against 4), 2 (the second test's fall-through) and 3 (the end).
    private static readonly TestedBody Tests = new(Body(Take, [],
        At(CilOperation.LoadArgument, 0), Number(3), To(CilOperation.BranchIfEqual, 7),
        At(CilOperation.LoadArgument, 0), Number(4), To(CilOperation.BranchIfEqual, 7),
        Op(CilOperation.Nop),
        Number(0), Op(CilOperation.Return)));

    [Fact]
    public void ASideNoValueTakesIsWithheldWithWhatArrived()
    {
        var arms = Tests.Find([true, false, false, true], 3);
        Assert.Equal((2, 3, "{3}"), Assert.Single(arms) is var arm ? (arm.Branch, arm.Target, arm.Arriving.ToString()) : default);
        Assert.False(arms[0].Accepted.Contains(3));
        Assert.True(arms[0].Accepted.Contains(4));
    }

    // The second test's block does not run, so its sides say nothing.
    [Fact]
    public void ABlockThatDoesNotRunWithholdsNothing() => Assert.DoesNotContain(Tests.Find([true, false, false, true], 3), static arm => arm.Branch == 5);

    [Fact]
    public void ABlockWithoutABranchOrWithEverySideRunningWithholdsNothing() => Assert.Empty(Tests.Find([true, true, true, true], 3, 4, 5));

    [Fact]
    public void EachArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new WithheldArmFinder().Find(null!, new ValueFlowGraph()));
        Assert.Throws<ArgumentNullException>(() => new WithheldArmFinder().Find(Tests.Method([true, true, true, true]), null!));
    }

    private sealed record TestedBody(ManagedMethodBody Body)
    {
        public ValueFlowMethod Method(bool[] runs) => new(Body, Summarizer().Summarize(Body), runs);

        public ImmutableArray<WithheldArm> Find(bool[] runs, params int[] arguments) => new WithheldArmFinder().Find(Method(runs),
            Flow(Body, null, [.. arguments.Select(static argument => (ValueNodeKey.Parameter(Take, 0), ValueSet.Of(argument)))]));
    }
}
