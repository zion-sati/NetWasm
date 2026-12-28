// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static Fusion.ShownBodies;
using static LocalValueFixtures;

public sealed class RepeatedStoreRewriterTests
{
    private static readonly RepeatedStoreRewriter Rewriter = new(Methods, Flow, Runner, Stores);

    private static CilMethodBody Rewritten(IntegerCode code)
    {
        var body = Ints(code);
        IntegerCode.Validate(body);
        var rewritten = Rewriter.Rewrite(body);
        IntegerCode.Validate(rewritten);
        for (var a = -1; a < 4; a++) Assert.Equal(IntegerCode.Run(body, a, 5, 6), IntegerCode.Run(rewritten, a, 5, 6));
        return rewritten;
    }

    [Fact]
    public void AValueTheLocalHoldsIsNotStoredAgain()
    {
        // s = a; i = s - 1; s = i + 1; return s;
        var rewritten = Rewritten(new IntegerCode().Arg(0).Store(0).Load(0).Ld(1).Op(CilOperation.Subtract).Store(1)
            .Load(1).Ld(1).Op(CilOperation.Add).Store(0).Load(0).Op(CilOperation.Return));

        Assert.Equal("LoadArgument:0 StoreLocal:0 LoadLocal:0 LoadInt32 Subtract StoreLocal:1 LoadLocal:0 Return", Show(rewritten));
    }

    [Fact]
    public void AValueEachWayLeavesTheLocalWithIsNotStoredAgain()
    {
        var rewritten = Rewritten(new IntegerCode().Arg(0).Go(CilOperation.BranchIfTrue, "other")
            .Ld(3).Store(0).Go(CilOperation.Branch, "both").Label("other").Ld(1).Op(CilOperation.Pop).Ld(3).Store(0)
            .Label("both").Ld(3).Store(0).Load(0).Op(CilOperation.Return));

        Assert.Equal(2, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.StoreLocal));
    }

    [Fact]
    public void AValueOnlyOneWayGivesIsStored()
    {
        var code = new IntegerCode().Ld(4).Store(0).Arg(0).Go(CilOperation.BranchIfTrue, "both").Ld(3).Store(0)
            .Label("both").Ld(3).Store(0).Load(0).Op(CilOperation.Return);

        Assert.Equal(code.Count, Rewritten(code).Instructions.Length);
    }

    [Fact]
    public void ABodyWithNoneComesBackAsItWas()
    {
        var body = Ints(new IntegerCode().Arg(0).Store(0).Arg(0).Store(0).Load(0).Op(CilOperation.Return));

        Assert.Same(body, Rewriter.Rewrite(body));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>("body", () => Rewriter.Rewrite(null!));
}
