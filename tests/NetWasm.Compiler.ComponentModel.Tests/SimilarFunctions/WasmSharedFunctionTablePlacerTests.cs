// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedFunctionTablePlacerTests
{
    private static readonly byte[] Imported = Section(2, Vec([.. Name("m"), .. Name("t"), 1, .. FuncrefTable(1)]));

    [Fact]
    public void AModuleWithoutATableGetsOne() => Assert.Equal(new(0, 0, IsModules: false), Place(false, Module()));

    // Servers may take no module that defines two tables. The limits may name a maximum or none.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheModulesOwnTableTakesThemBehindItsEntries(bool needed)
    {
        Assert.Equal(new(0, 200, IsModules: true), Place(needed, Module(Section(4, Vec([0x70, 0, .. U(200)])))));
        Assert.Equal(new(0, 3, IsModules: true), Place(needed, Module(Section(4, Vec([0x70, 1, 3, 9], FuncrefTable(1))), Section(7, Vec(Export(1), [.. Name("run"), 0, 0])))));
    }

    // One that others see, one of another kind, and one with 64-bit slots stay as they are.
    [Fact]
    public void AnotherTableIsAddedOnlyWhereTheModuleNeedsReferenceTypesAnyway()
    {
        byte[][] modules =
        [
            Module(Imported), Module(Section(4, Vec(FuncrefTable(1))), Section(7, Vec(Export(0)))),
            Module(Section(4, Vec([0x6f, 0, 1]))), Module(Section(4, Vec([0x70, 4, 1]))),
        ];
        foreach (var module in modules)
        {
            Assert.Null(Place(false, module));
            Assert.Equal(new(1, 0, IsModules: false), Place(true, module));
        }
        Assert.Equal(new(2, 0, IsModules: false), Place(true, Module(Imported, Section(4, Vec(FuncrefTable(1))))));
    }

    // table.get, table.set, table.init, table.copy, table.grow, table.size and table.fill, then elem.drop and memory.fill.
    [Theory]
    [InlineData(new byte[] { 0x25, 0 }, true)]
    [InlineData(new byte[] { 0x26, 0 }, true)]
    [InlineData(new byte[] { 0xfc, 12, 0, 0 }, true)]
    [InlineData(new byte[] { 0xfc, 14, 0, 0 }, true)]
    [InlineData(new byte[] { 0xfc, 15, 0 }, true)]
    [InlineData(new byte[] { 0xfc, 16, 0 }, true)]
    [InlineData(new byte[] { 0xfc, 17, 0 }, true)]
    [InlineData(new byte[] { 0xfc, 13, 0 }, false)]
    [InlineData(new byte[] { 0xfc, 11, 0 }, false)]
    public void ATableThatTheCodeReadsOrChangesStaysAsItIs(byte[] instruction, bool stays)
    {
        var module = Module(
            Section(1, Vec(Types)), Section(3, Vec(U(1), U(1), U(1))), Section(4, Vec(FuncrefTable(1))),
            Section(10, Vec(Body([], [0x01]), Body([], [0x01], instruction), Body([]))));

        Assert.Equal(stays ? new(1, 0, IsModules: false) : new(0, 1, IsModules: true), Place(true, module));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmSharedFunctionTablePlacer(null!));
        Assert.Throws<ArgumentNullException>(() => Place(true, null!));
    }

    private static byte[] Export(uint table) => [.. Name("table"), 1, .. U(table)];

    private static WasmSharedFunctionTable? Place(bool needed, byte[] module) => new WasmSharedFunctionTablePlacer(new Answer(needed)).Place(module);

    private sealed class Answer(bool needed) : IWasmReferenceTypesReader
    {
        public bool Needs(byte[] coreModule) => needed;
    }
}
