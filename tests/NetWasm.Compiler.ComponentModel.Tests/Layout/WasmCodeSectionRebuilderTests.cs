// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmCodeSectionRebuilderTests
{
    private static readonly byte[] NoLocals = [0x00];
    private static readonly (byte[], byte[])[] Types = [([I32], [])];
    private readonly WasmCodeSectionRebuilder _rebuilder = new();

    [Fact]
    public void BodiesLeftNullComeBackAsTheyWere()
    {
        var module = Module(Types, [new(0, NoLocals, Code(Get(0), Op(Drop))), new(0, NoLocals, Code(Op(Nop)))],
            ("producers", [0x00]));
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", module));

        var rebuilt = _rebuilder.Rebuild(module, parsed.Bodies, [null, null]);

        Assert.Equal(module, rebuilt);
    }

    [Fact]
    public void AGivenBodyReplacesTheOneAtItsIndexAndNothingElseMoves()
    {
        byte[] names = [0x01, 0x04, 0x01, 0x00, .. Name("f")];
        var module = Module(Types, [new(0, NoLocals, Code(Get(0), Op(Drop))), new(0, NoLocals, Code(Op(Nop)))],
            ("name", names), ("producers", [0x00]));
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", module));
        var original = Bodies(module);
        byte[] replacement = [.. NoLocals, .. Code(Op(Nop, Nop, Nop), Get(0), Op(Drop)), End];

        var rebuilt = _rebuilder.Rebuild(module, parsed.Bodies, [replacement, null]);

        Assert.Equal([replacement, original[1]], Bodies(rebuilt));
        Assert.Equal(module[..8], rebuilt[..8]);
        var reparsed = WasmMergeModule.Parse(new WasmMergeInput("core module", rebuilt));
        Assert.Equal(parsed.Functions, reparsed.Functions);
        Assert.Equal(parsed.Types.Count, reparsed.Types.Count);
        byte[] customs = [0x00, .. Unsigned((uint)(Name("name").Length + names.Length)), .. Name("name"), .. names,
            0x00, .. Unsigned((uint)Name("producers").Length + 1), .. Name("producers"), 0x00];
        Assert.Equal(customs, rebuilt[^customs.Length..]);
    }
}
