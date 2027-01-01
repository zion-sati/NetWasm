// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

public sealed class TieBreakTestSplitterTests
{
    [Fact]
    public void EveryTestOfATieBreakDecidesAsBefore()
    {
        foreach (var branch in SeveralKeys.Branches)
        {
            foreach (var against in new[] { -2, -1, 0, 1, 2 })
            {
                var body = TieBreak(against, branch);

                var result = SeveralKeys.AssertEquivalent(Splitter(), body, $"{branch} {against}");

                // The selects left are the comparison's own two.
                Assert.Equal(2, result.Count(CilOperation.Select));
                Assert.Equal(2, result.Count(branch));
                Assert.Equal(body.MaxStack, result.MaxStack);
            }
        }
    }

    // What inlining cut off between the comparison and its store is taken out first.
    [Fact]
    public void WhatIsCutOffGoesFirst()
    {
        var body = Test(new IntegerCode().Compare(0, 1).Op(CilOperation.Nop).Store(0)).Ends();

        Assert.Same(body, Splitter().Rewrite(body));
        SeveralKeys.AssertEquivalent(Splitter(new NopDropper()), body);
    }

    [Theory]
    [InlineData("two stores")]
    [InlineData("no comparison")]
    [InlineData("another local")]
    [InlineData("another condition")]
    [InlineData("two values")]
    [InlineData("a value from below")]
    [InlineData("a value that may throw")]
    [InlineData("a long value")]
    [InlineData("entered at the value")]
    [InlineData("entered at the condition")]
    [InlineData("a value of the test's own")]
    [InlineData("no branch")]
    [InlineData("a protected block")]
    public void OtherwiseTheBodyStays(string shape)
    {
        var body = Kept(shape);
        IntegerCode.Validate(body);

        Assert.Same(body, Splitter().Rewrite(body));
    }

    [Fact]
    public void ABodyWithAProofStays()
    {
        var body = TieBreak(0, CilOperation.BranchIfLessThanSigned);

        var bounds = body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) };
        var checks = body with { IntegerCheckProof = new(body.Instructions, [], []) };

        Assert.Same(bounds, Splitter().Rewrite(bounds));
        Assert.Same(checks, Splitter().Rewrite(checks));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (graphs, stacks) = (SeveralKeys.Graphs, SeveralKeys.Stacks);
        var effects = new PureInstructionEffectReader(new ArgumentKindReader());
        var entries = new BranchEntryCounter();
        var results = new ComparisonResultLocalFinder();
        var cutOff = new NopDropper();

        Assert.Throws<ArgumentNullException>(() => new TieBreakTestSplitter(null!, stacks, effects, entries, results, cutOff));
        Assert.Throws<ArgumentNullException>(() => new TieBreakTestSplitter(graphs, null!, effects, entries, results, cutOff));
        Assert.Throws<ArgumentNullException>(() => new TieBreakTestSplitter(graphs, stacks, null!, entries, results, cutOff));
        Assert.Throws<ArgumentNullException>(() => new TieBreakTestSplitter(graphs, stacks, effects, null!, results, cutOff));
        Assert.Throws<ArgumentNullException>(() => new TieBreakTestSplitter(graphs, stacks, effects, entries, null!, cutOff));
        Assert.Throws<ArgumentNullException>(() => new TieBreakTestSplitter(graphs, stacks, effects, entries, results, null!));
        Assert.Throws<ArgumentNullException>(() => Splitter().Rewrite(null!));
    }

    private static CilMethodBody TieBreak(int against, CilOperation branch) =>
        Test(new IntegerCode().Compare(0, 1).Store(0), against, branch).Ends();

    private static IntegerCode Test(IntegerCode code, int against = 0, CilOperation branch = CilOperation.BranchIfLessThanSigned) =>
        code.Load(0).Arg(2).Ld(1).Op(CilOperation.Subtract).Load(0).Op(CilOperation.Select).Ld(against).Go(branch, "taken");

    private static CilMethodBody Kept(string shape)
    {
        var code = new IntegerCode();
        if (shape == "a value from below") code.Ld(3);
        code.Compare(0, 1);
        if (shape == "no comparison") code.Ld(0).Op(CilOperation.Add);
        code.Store(0);
        if (shape == "two stores") code.Ld(1).Store(0);
        if (shape == "another local") code.Ld(1).Store(1);
        if (shape is "a protected block")
        {
            return Test(code.Go(CilOperation.Leave, "after").Label("finally").Op(CilOperation.EndFinally).Label("after"))
                .Ld(1).Op(CilOperation.Return).Label("taken").Ld(2).Op(CilOperation.Return)
                .Body(SeveralKeys.Locals, code => [new(CilExceptionRegionKind.Finally, 0, code["finally"], code["finally"], 1, null, null)]);
        }
        switch (shape)
        {
            case "another condition":
                return code.Load(0).Arg(2).Arg(0).Op(CilOperation.Select).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "two values":
                return code.Load(0).Arg(2).Arg(0).Load(0).Op(CilOperation.Select).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken")
                    .Op(CilOperation.Pop).Ld(1).Op(CilOperation.Return).Label("taken").Op(CilOperation.Pop).Ld(2).Op(CilOperation.Return)
                    .Body(SeveralKeys.Locals);
            case "a value from below":
                return code.Load(0).Op(CilOperation.Add).Load(0).Load(0).Op(CilOperation.Select).Ld(0)
                    .Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "a value that may throw":
                return code.Load(0).Ld(8).Arg(2).Op(CilOperation.Divide).Load(0).Op(CilOperation.Select).Ld(0)
                    .Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "a long value":
                code.Load(0).Arg(2);
                for (var added = 0; added < TieBreakTestSplitter.OtherValueInstructionLimit; added += 2) code.Ld(1).Op(CilOperation.Add);
                return code.Load(0).Op(CilOperation.Select).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "entered at the value":
                return code.Load(0).Arg(2).Go(CilOperation.BranchIfTrue, "value").Label("value").Arg(1).Load(0).Op(CilOperation.Select).Ld(0)
                    .Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "entered at the condition":
                return code.Load(0).Arg(1).Arg(2).Go(CilOperation.BranchIfTrue, "condition").Op(CilOperation.Pop).Arg(2).Label("condition").Load(0)
                    .Op(CilOperation.Select).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "a value of the test's own":
                return code.Load(0).Arg(2).Load(0).Op(CilOperation.Select).Arg(1).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "no branch":
                return code.Load(0).Arg(2).Load(0).Op(CilOperation.Select).Ld(0).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Return)
                    .Body(SeveralKeys.Locals);
            case "another local":
                return code.Load(1).Arg(2).Load(1).Op(CilOperation.Select).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            default:
                return Test(code).Ends();
        }
    }

    private static TieBreakTestSplitter Splitter(IMethodRewriteRule? cutOff = null) =>
        new(SeveralKeys.Graphs, SeveralKeys.Stacks, new PureInstructionEffectReader(new ArgumentKindReader()), new BranchEntryCounter(),
            new ComparisonResultLocalFinder(), cutOff ?? new Unchanged());

    private sealed class Unchanged : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
