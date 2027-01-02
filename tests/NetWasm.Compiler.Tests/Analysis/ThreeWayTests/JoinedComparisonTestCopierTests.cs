// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

public sealed class JoinedComparisonTestCopierTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachWayToAJoinedTestGetsItsOwn(bool jumpsWithTheLocal)
    {
        foreach (var branch in SeveralKeys.Branches)
        {
            foreach (var against in new[] { -2, -1, 0, 1, 2 })
            {
                var result = SeveralKeys.AssertEquivalent(Copier(), Joined(jumpsWithTheLocal, against, branch), $"{branch} {against}");

                Assert.Equal(2, result.Count(branch));
            }
        }
    }

    [Theory]
    [InlineData("another value")]
    [InlineData("another local")]
    [InlineData("no constant")]
    [InlineData("no test")]
    [InlineData("a loop's header")]
    [InlineData("no jump")]
    [InlineData("a protected block")]
    public void OtherwiseTheBodyStays(string shape)
    {
        var body = Kept(shape);
        IntegerCode.Validate(body);

        Assert.Same(body, Copier().Rewrite(body));
    }

    [Fact]
    public void ABodyWithAProofStays()
    {
        var body = Joined(false, 0, CilOperation.BranchIfLessThanSigned);

        var bounds = body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, []) };
        var checks = body with { IntegerCheckProof = new(body.Instructions, [], []) };

        Assert.Same(bounds, Copier().Rewrite(bounds));
        Assert.Same(checks, Copier().Rewrite(checks));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var results = new ComparisonResultLocalFinder();

        Assert.Throws<ArgumentNullException>(() => new JoinedComparisonTestCopier(null!, new BlockWalker(), results));
        Assert.Throws<ArgumentNullException>(() => new JoinedComparisonTestCopier(SeveralKeys.Graphs, null!, results));
        Assert.Throws<ArgumentNullException>(() => new JoinedComparisonTestCopier(SeveralKeys.Graphs, new BlockWalker(), null!));
        Assert.Throws<ArgumentNullException>(() => Copier().Rewrite(null!));
    }

    // The first key's result where it is not 0, the second key's comparison where it is.
    private static CilMethodBody Joined(bool jumpsWithTheLocal, int against, CilOperation branch)
    {
        var code = new IntegerCode().Compare(0, 1).Store(0).Load(0);
        code = jumpsWithTheLocal
            ? code.Go(CilOperation.BranchIfFalse, "tie").Load(0).Go(CilOperation.Branch, "test").Label("tie").Compare(1, 2)
            : code.Go(CilOperation.BranchIfTrue, "decided").Compare(1, 2).Go(CilOperation.Branch, "test").Label("decided").Load(0);
        return code.Label("test").Ld(against).Go(branch, "taken").Ends();
    }

    private static CilMethodBody Kept(string shape)
    {
        var code = new IntegerCode().Compare(0, 1).Store(0);
        switch (shape)
        {
            case "another value":
                return Test(code.Load(0).Go(CilOperation.BranchIfTrue, "decided").Arg(2).Go(CilOperation.Branch, "test").Label("decided").Load(0)).Ends();
            case "another local":
                return Test(code.Arg(2).Store(1).Load(0).Go(CilOperation.BranchIfTrue, "decided").Load(1).Go(CilOperation.Branch, "test")
                    .Label("decided").Load(0)).Ends();
            case "no constant":
                return code.Load(0).Go(CilOperation.BranchIfTrue, "decided").Compare(1, 2).Go(CilOperation.Branch, "test").Label("decided").Load(0)
                    .Label("test").Arg(2).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            case "no test":
                return code.Load(0).Go(CilOperation.BranchIfTrue, "decided").Compare(1, 2).Go(CilOperation.Branch, "test").Label("decided").Load(0)
                    .Label("test").Ld(1).Op(CilOperation.Add).Op(CilOperation.Return).Body(SeveralKeys.Locals);
            case "a loop's header":
                return code.Compare(1, 2).Go(CilOperation.Branch, "test").Label("again").Arg(2)
                    .Label("test").Ld(0).Go(CilOperation.BranchIfLessThanSigned, "again").Ld(1).Op(CilOperation.Return).Body(SeveralKeys.Locals);
            case "no jump":
                return code.Load(0).Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken").Ends();
            default:
                return Test(code.Go(CilOperation.Leave, "after").Label("finally").Op(CilOperation.EndFinally).Label("after")
                        .Load(0).Go(CilOperation.BranchIfTrue, "decided").Compare(1, 2).Go(CilOperation.Branch, "test").Label("decided").Load(0))
                    .Ld(1).Op(CilOperation.Return).Label("taken").Ld(2).Op(CilOperation.Return)
                    .Body(SeveralKeys.Locals, code => [new(CilExceptionRegionKind.Finally, 0, code["finally"], code["finally"], 1, null, null)]);
        }

        static IntegerCode Test(IntegerCode code) => code.Label("test").Ld(0).Go(CilOperation.BranchIfLessThanSigned, "taken");
    }

    private static JoinedComparisonTestCopier Copier() => new(SeveralKeys.Graphs, new BlockWalker(), new ComparisonResultLocalFinder());
}
