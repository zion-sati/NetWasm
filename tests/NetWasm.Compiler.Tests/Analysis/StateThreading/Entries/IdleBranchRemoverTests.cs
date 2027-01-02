// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

using static Fusion.ShownBodies;

public sealed class IdleBranchRemoverTests
{
    private static readonly IdleBranchRemover Remover = new();

    // Both ways of each test lead to the code after it, past instructions that do nothing or right on.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ATestThatDecidesNothingOnlyTakesItsValue(CilOperation test)
    {
        var body = new IntegerCode().Arg(0).Go(test, "next").Label("next").Arg(1).Go(test, "later").Op(CilOperation.Nop).Op(CilOperation.Nop)
            .Label("later").Ld(2).Op(CilOperation.Return).Body();

        var rewritten = Remover.Rewrite(body);

        IntegerCode.Validate(rewritten);
        Assert.Equal("LoadArgument:0 Pop LoadArgument:1 Pop Nop Nop LoadInt32 Return", Show(rewritten));
    }

    [Theory]
    [InlineData("past code")]
    [InlineData("back")]
    [InlineData("two values")]
    [InlineData("always")]
    public void AnyOtherBranchStays(string why)
    {
        var code = new IntegerCode().Label("start").Arg(0);
        code = why switch
        {
            "past code" => code.Go(CilOperation.BranchIfTrue, "end").Ld(1).Store(0),
            "back" => code.Go(CilOperation.BranchIfTrue, "start"),
            "two values" => code.Arg(1).Go(CilOperation.BranchIfEqual, "end"),
            _ => code.Op(CilOperation.Pop).Go(CilOperation.Branch, "end"),
        };
        var body = code.Label("end").Ld(2).Op(CilOperation.Return).Body([CliValueKind.I4]);

        Assert.Same(body, Remover.Rewrite(body));
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>(() => Remover.Rewrite(null!));
}
