// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class OutlineOperandsTests
{
    [Fact]
    public void ALabelNamesTheConstructAsManyOutAsItsNumber()
    {
        var body = Read(Body(Locals(), Block, Block, Br(1), End, End, Get(0)));

        Assert.Equal(1, OutlineOperands.Target(body.Instructions[2], 0));
        Assert.Equal(0, OutlineOperands.Target(body.Instructions[2], 1));
        Assert.Equal(-1, OutlineOperands.Target(body.Instructions[2], 2));
        Assert.Equal(0x40, OutlineOperands.BlockType(body, 0));
    }

    [Fact]
    public void ALocalPastTheBodysFails()
    {
        var body = Read(Body(Locals(), Get(0), Get(5)));

        Assert.Equal(0, OutlineOperands.Local(body, 0));
        Assert.Contains("Instruction 1 names local 5, past the body's 1",
            Assert.Throws<InvalidOperationException>(() => OutlineOperands.Local(body, 1)).Message, StringComparison.Ordinal);
    }
}
