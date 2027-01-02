// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmReferenceTypesReaderTests
{
    // One table is WebAssembly 1.0's; a second one and exceptions need reference types.
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, true, true)]
    [InlineData(1, false, false)]
    [InlineData(1, true, true)]
    [InlineData(2, false, true)]
    public void ASecondTableOrATagNeedsThem(int tables, bool tag, bool needed)
    {
        var module = Module(
        [
            Section(1, Vec(Types)),
            Section(4, Vec([.. Enumerable.Repeat(FuncrefTable(1), tables)])),
            .. tag ? new[] { Section(13, Vec([0, 1])) } : [],
        ]);

        Assert.Equal(needed, new WasmReferenceTypesReader().Needs(module));
    }

    [Fact]
    public void AnImportedTableAndAnImportedTagCount()
    {
        byte[] table = [.. Name("m"), .. Name("t"), 1, .. FuncrefTable(1)];
        byte[] tag = [.. Name("m"), .. Name("e"), 4, 0, 1];

        Assert.False(new WasmReferenceTypesReader().Needs(Module(Section(1, Vec(Types)), Section(2, Vec(table)))));
        Assert.True(new WasmReferenceTypesReader().Needs(Module(Section(1, Vec(Types)), Section(2, Vec(table, tag)))));
    }

    [Fact]
    public void RejectsAMissingModule() => Assert.Throws<ArgumentNullException>(() => new WasmReferenceTypesReader().Needs(null!));
}
