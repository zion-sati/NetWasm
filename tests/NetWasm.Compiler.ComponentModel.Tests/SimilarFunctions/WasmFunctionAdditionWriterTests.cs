// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmFunctionAdditionWriterTests
{
    private static readonly byte[] AddedType = FuncType([I32, I32], [I32]);
    private static readonly byte[] Kept = Body([], Get(0));
    private static readonly byte[] Memory = Section(5, Vec(Limits(1)));
    private static readonly byte[] Tag = Section(13, Vec([0, 1]));
    private static readonly byte[] DataCount = Section(12, U(0));
    private static readonly byte[] Data = Section(11, Vec());
    private static readonly byte[] Names = Custom("name", [1, 1, 0]);

    // The first table has the short form of element segment; the sections go where the format wants them.
    [Fact]
    public void AModuleWithoutATableGetsOne()
    {
        var module = Module(
            Custom("first", []), Section(1, Vec(Types)), Section(3, Vec(U(0), U(0))), Memory, Tag, DataCount,
            Section(10, Vec(Kept, Kept)), Data, Names);

        var written = Write(module, Additions(new(0, 0, IsModules: false), [1, 2, 1]));

        Assert.Equal(Module(
            Custom("first", []), Section(1, Vec([.. Types, AddedType])), Section(3, Vec(U(0), U(0), U(3))),
            Section(4, Vec([0x70, 1, 3, 3])), Memory, Tag, Section(9, Vec([0, 0x41, 0, 0x0b, .. Vec(U(1), U(2), U(1))])), DataCount,
            Section(10, Vec(Kept, Body([], Call(2)), Body([], Get(1)))), Data, Names), written);
    }

    [Fact]
    public void TheModulesOwnTablesAndSegmentsStayAsTheyAre()
    {
        byte[] imported = Section(2, Vec([.. Name("m"), .. Name("t"), 1, .. FuncrefTable(1)]));
        byte[] table = FuncrefTable(2);
        byte[] segment = [0, 0x41, 1, 0x0b, .. Vec(U(0))];
        var module = Module(
            Section(1, Vec(Types)), imported, Section(3, Vec(U(0), U(0))), Section(4, Vec(table)), Section(9, Vec(segment)),
            Section(10, Vec(Kept, Kept)));

        var written = Write(module, Additions(new(2, 0, IsModules: false), [1]));

        Assert.Equal(Module(
            Section(1, Vec([.. Types, AddedType])), imported, Section(3, Vec(U(0), U(0), U(3))), Section(4, Vec(table, [0x70, 1, 1, 1])),
            Section(9, Vec(segment, [2, 2, 0x41, 0, 0x0b, 0, .. Vec(U(1))])),
            Section(10, Vec(Kept, Body([], Call(2)), Body([], Get(1))))), written);
    }

    // Its first table grows by the functions, and so does the most it may hold; the others stay. The most is the format's at most.
    [Fact]
    public void TheModulesOwnTableGrows()
    {
        byte[] segment = [0, 0x41, 1, 0x0b, .. Vec(U(0))];
        byte[] Written(byte[] first) => Write(Module(
            Section(1, Vec(Types)), Section(3, Vec(U(0), U(0))), Section(4, Vec(first, FuncrefTable(5))), Section(9, Vec(segment)),
            Section(10, Vec(Kept, Kept))), Additions(new(0, 100, IsModules: true), [1, 0]));
        byte[] Expected(byte[] first) => Module(
            Section(1, Vec([.. Types, AddedType])), Section(3, Vec(U(0), U(0), U(3))), Section(4, Vec(first, FuncrefTable(5))),
            Section(9, Vec(segment, [0, .. Const(100), 0x0b, .. Vec(U(1), U(0))])),
            Section(10, Vec(Kept, Body([], Call(2)), Body([], Get(1)))));

        Assert.Equal(Expected([0x70, 0, 102]), Written([0x70, 0, 100]));
        Assert.Equal(Expected([0x70, 1, 102, .. U(302)]), Written([0x70, 1, 100, .. U(300)]));
        Assert.Equal(Expected([0x70, 1, 102, .. U(uint.MaxValue)]), Written([0x70, 1, 100, .. U(uint.MaxValue - 1)]));
    }

    [Fact]
    public void WithoutFunctionsForItNoTableIsAdded()
    {
        var module = Module(
            Section(1, Vec(Types)), Section(3, Vec(U(0), U(0))), Section(4, Vec(FuncrefTable(2))), Section(9, Vec()), Section(10, Vec(Kept, Kept)));

        var written = Write(module, Additions(null, []));

        Assert.Equal(Module(
            Section(1, Vec([.. Types, AddedType])), Section(3, Vec(U(0), U(0), U(3))), Section(4, Vec(FuncrefTable(2))), Section(9, Vec()),
            Section(10, Vec(Kept, Body([], Call(2)), Body([], Get(1))))), written);
    }

    [Fact]
    public void ASectionOfCodeOffsetsIsRejected()
    {
        var module = Module(Section(1, Vec(Types)), Section(3, Vec(U(0), U(0))), Section(10, Vec(Kept, Kept)), Custom(".debug_line", []));

        Assert.Throws<CompilerException>(() => Write(module, Additions(null, [])));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var writer = new WasmFunctionAdditionWriter(new WasmOffsetSectionGuard());
        Assert.Throws<ArgumentNullException>(() => new WasmFunctionAdditionWriter(null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, Additions(null, [])));
        Assert.Throws<ArgumentNullException>(() => writer.Write([], null!));
    }

    // One type, one function of it, a new body for the second function and the table's functions.
    private static WasmFunctionAdditions Additions(WasmSharedFunctionTable? table, uint[] functions) => new(
        [AddedType], [new(3, Content(Body([], Get(1))))], [null, Content(Body([], Call(2)))], table is null ? null : new(table, functions));

    private static byte[] Write(byte[] module, WasmFunctionAdditions additions) =>
        new WasmFunctionAdditionWriter(new WasmOffsetSectionGuard()).Write(module, additions);
}
