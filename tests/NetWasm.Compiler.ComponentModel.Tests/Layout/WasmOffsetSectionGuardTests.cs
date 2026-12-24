// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmOffsetSectionGuardTests
{
    private readonly WasmOffsetSectionGuard _guard = new();

    [Fact]
    public void AModuleWithoutCustomSectionsPasses() => Check();

    // Names, producers and unrelated custom sections hold no code offsets, and a name only close to a forbidden one is
    // not it.
    [Theory]
    [InlineData("producers")]
    [InlineData(".debugger")]
    [InlineData("debug_line")]
    [InlineData("metadata.codes")]
    [InlineData("sourceMappingURL2")]
    [InlineData("SourceMappingURL")]
    public void SectionsThatHoldNoCodeOffsetsPass(string section) => Check((section, [0x00]));

    // Debug information, code metadata and source maps refer to code offsets, which the layout moves.
    [Theory]
    [InlineData(".debug_")]
    [InlineData(".debug_line")]
    [InlineData("metadata.code.")]
    [InlineData("metadata.code.branch_hint")]
    [InlineData("sourceMappingURL")]
    public void ASectionThatReferToCodeOffsetsStopsTheLayoutNamingIt(string section)
    {
        var error = Assert.Throws<CompilerException>(() => Check(("producers", [0x00]), (section, [0x00])));

        Assert.Contains($"'{section}'", error.Message, StringComparison.Ordinal);
    }

    private void Check(params (string Name, byte[] Contents)[] sections)
    {
        var module = Module([([I32], [])], [], sections);
        _guard.Check(module, WasmMergeModule.Parse(new WasmMergeInput("core module", module)).CustomSections);
    }
}
