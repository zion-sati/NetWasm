// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class NopDropperTests
{
    [Fact]
    public void ABranchToANopGoesToWhatFollows()
    {
        var body = new IntegerCode().Op(CilOperation.Nop).Arg(0).Go(CilOperation.BranchIfTrue, "nop").Ld(1).Op(CilOperation.Return)
            .Label("nop").Op(CilOperation.Nop).Op(CilOperation.Nop).Ld(2).Op(CilOperation.Return).Body([]);

        var result = new NopDropper().Rewrite(body);

        IntegerCode.Validate(result);
        Assert.Equal(6, result.Instructions.Length);
        Assert.Equal([1, 2], new[] { IntegerCode.Run(result, 0, 0, 0), IntegerCode.Run(result, 1, 0, 0) });
    }

    [Fact]
    public void ABodyWithoutOneStays()
    {
        var body = new IntegerCode().Ld(1).Op(CilOperation.Return).Body([]);

        Assert.Same(body, new NopDropper().Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => new NopDropper().Rewrite(null!));
    }
}
