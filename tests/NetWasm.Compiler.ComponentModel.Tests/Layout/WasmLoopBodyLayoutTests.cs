// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmLoopBodyLayoutTests
{
    private static readonly byte[] NoLocals = [0x00];
    private readonly WasmLoopBodyLayout _layout = new(new WasmLoopBodyPlanner(), new WasmLoopBodyWriter());

    [Fact]
    public void ABodyWithoutLoopsStaysAsItIs()
    {
        var result = Lay(Code(Get(0), Op(Drop)));

        Assert.Null(result.Body);
        Assert.Equal(default, result.Counts);
    }

    [Fact]
    public void ALoopThatChangesNothingStaysAsItIs()
    {
        var result = Lay(Code(Op(Loop, Empty), Get(0), Op(BrIf, 0, End)));

        Assert.Null(result.Body);
        Assert.Equal(default, result.Counts);
    }

    [Fact]
    public void ABodyWhoseLoopExitsConditionallyIsLaidOutWithItsCounts()
    {
        var result = Lay(Code(
            Op(Block, Empty, Loop, Empty), Get(0), Op(BrIf, 1),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, End)));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(
            [.. NoLocals, .. Code(
                Op(Block, Empty, Loop, Empty), Get(0), Op(If, Empty, Br, 2, End),
                Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, End)), End],
            Assert.IsType<byte[]>(result.Body));
    }

    private WasmLoopBodyLayoutResult Lay(byte[] code)
    {
        (byte[], byte[])[] types = [([I32], [])];
        var module = Module(types, [new(0, NoLocals, code)]);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", module));
        var signatures = new WasmFunctionSignatureReader().Read(module, parsed.Types);
        return _layout.Lay(module, parsed.Bodies[0], signatures[0], signatures);
    }
}
