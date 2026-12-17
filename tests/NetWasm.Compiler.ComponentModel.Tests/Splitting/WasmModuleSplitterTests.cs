// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Splitting;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.Splitting;

// The splitter cuts lazily loaded pieces from a core module without renumbering it: a moved function's body becomes a
// stand-in that calls through the split table, and its piece imports what it needs from the main module and fills its
// table slots when instantiated. Each test compares the exact modules it writes.
public sealed class WasmModuleSplitterTests
{
    private const byte FunctionKind = 0, TableKind = 1, MemoryKind = 2, GlobalKind = 3, TagKind = 4;

    private static readonly WasmModuleSplitter Splitter = new();

    // () -> () and (i32) -> ().
    private static readonly byte[] Types = Section(1, Vec(FuncType([], []), FuncType([0x7f], [])));

    [Fact]
    public void MovesAFunctionIntoAPieceBehindAStandInThatCallsThroughTheSplitTable()
    {
        // f0 throws "not loaded", f1 (exported) calls f2, f2 moves and calls f3, which stays.
        var module = Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0), U(0))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(Export("main", FunctionKind, 1))),
            Section(10, Vec(Body([], [0x00]), Body([], [0x10, 2]), Body([], [0x10, 3]), Body([], []))));

        var result = Splitter.Split(new(module, [new("p", [2])], NotLoadedFunction: 0));

        // The split table goes in before the memory section, and the main module exports what the piece imports.
        Assert.Equal(Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0), U(0))),
            Section(4, Vec(SplitTable(1))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(
                Export("main", FunctionKind, 1),
                Export("netwasm.split.memory", MemoryKind, 0),
                Export("netwasm.split.table", TableKind, 0),
                Export("netwasm.split.f3", FunctionKind, 3))),
            Section(10, Vec(Body([], [0x00]), Body([], [0x10, 2]), StandIn(slot: 0, piece: 0, notLoaded: 0, table: 0, type: 0), Body([], [])))),
            result.MainModule);
        var piece = Assert.Single(result.Pieces);
        Assert.Equal("p: 2 from slot 0", Describe(piece));
        // The piece imports f3, the table and the memory, defines f2 with its call renumbered to the import, and fills
        // slot 0 with it.
        Assert.Equal(Module(
            Types,
            Section(2, Vec(
                ImportFunction("netwasm.split.main", "f3", 0),
                [.. Name("netwasm.split.main"), .. Name("table"), TableKind, 0x70, .. Limits(1)],
                [.. Name("netwasm.split.main"), .. Name("memory"), MemoryKind, .. Limits(1)])),
            Section(3, Vec(U(0))),
            Section(9, Vec(Segment(firstSlot: 0, 1))),
            Section(10, Vec(Body([], [0x10, 0])))),
            piece.Module);
        Assert.Empty(result.Kept);
    }

    [Fact]
    public void AddsTheSplitTableAfterTheModulesOwnTablesAndUsesItsIndex()
    {
        var module = Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0))),
            Section(4, Vec(FuncrefTable(2))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(Export("main", FunctionKind, 1))),
            Section(10, Vec(Body([], [0x00]), Body([], [0x10, 2]), Body([], []))));

        var result = Splitter.Split(new(module, [new("p", [2])], NotLoadedFunction: 0));

        Assert.Equal(Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0))),
            Section(4, Vec(FuncrefTable(2), SplitTable(1))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(
                Export("main", FunctionKind, 1),
                Export("netwasm.split.memory", MemoryKind, 0),
                Export("netwasm.split.table", TableKind, 1))),
            Section(10, Vec(Body([], [0x00]), Body([], [0x10, 2]), StandIn(slot: 0, piece: 0, notLoaded: 0, table: 1, type: 0)))),
            result.MainModule);
    }

    // A module without an export section gets one where the section order puts it, before the start section; the
    // started function stays in the main module.
    [Fact]
    public void AddsAnExportSectionBeforeTheStartSectionAndKeepsTheStartedFunction()
    {
        var module = Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0))),
            Section(5, Vec(Limits(1))),
            Section(8, U(1)),
            Section(10, Vec(Body([], [0x00]), Body([], [0x10, 2]), Body([], []))));

        var result = Splitter.Split(new(module, [new("p", [1, 2])], NotLoadedFunction: 0));

        Assert.Equal(Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0))),
            Section(4, Vec(SplitTable(1))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(Export("netwasm.split.memory", MemoryKind, 0), Export("netwasm.split.table", TableKind, 0))),
            Section(8, U(1)),
            Section(10, Vec(Body([], [0x00]), Body([], [0x10, 2]), StandIn(slot: 0, piece: 0, notLoaded: 0, table: 0, type: 0)))),
            result.MainModule);
        Assert.Equal(new[] { (1u, "exported or started") }, result.Kept);
        Assert.Equal("p: 2 from slot 0", Describe(Assert.Single(result.Pieces)));
    }

    // The piece imports every tag and global of the main module, which exports them, and an imported memory's type;
    // a moved function with parameters forwards them to the piece's function.
    [Fact]
    public void ThePieceImportsTheTagsGlobalsAndAnImportedMemory()
    {
        var module = Module(
            Types,
            Section(2, Vec(ImportFunction("host", "h", 0), ImportMemory("env", "memory", 2))),
            Section(3, Vec(U(1), U(1))),
            Section(13, Vec([0x00, .. U(1)])),
            Section(6, Vec(I32Global(5))),
            Section(10, Vec(Body([], [0x00]), Body([], [0x20, 0, 0x1a, 0x10, 0]))));

        var result = Splitter.Split(new(module, [new("p", [2])], NotLoadedFunction: 1));

        Assert.Equal(Module(
            Types,
            Section(2, Vec(ImportFunction("host", "h", 0), ImportMemory("env", "memory", 2))),
            Section(3, Vec(U(1), U(1))),
            Section(4, Vec(SplitTable(1))),
            Section(13, Vec([0x00, .. U(1)])),
            Section(6, Vec(I32Global(5))),
            Section(7, Vec(
                Export("netwasm.split.memory", MemoryKind, 0),
                Export("netwasm.split.table", TableKind, 0),
                Export("netwasm.split.tag0", TagKind, 0),
                Export("netwasm.split.global0", GlobalKind, 0),
                Export("netwasm.split.f0", FunctionKind, 0))),
            Section(10, Vec(Body([], [0x00]), StandIn(slot: 0, piece: 0, notLoaded: 1, table: 0, type: 1, parameters: 1)))),
            result.MainModule);
        Assert.Equal(Module(
            Types,
            Section(2, Vec(
                ImportFunction("netwasm.split.main", "f0", 0),
                [.. Name("netwasm.split.main"), .. Name("table"), TableKind, 0x70, .. Limits(1)],
                [.. Name("netwasm.split.main"), .. Name("memory"), MemoryKind, .. Limits(2)],
                [.. Name("netwasm.split.main"), .. Name("tag0"), TagKind, 0x00, .. U(1)],
                [.. Name("netwasm.split.main"), .. Name("global0"), GlobalKind, 0x7f, 0x00])),
            Section(3, Vec(U(1))),
            Section(9, Vec(Segment(firstSlot: 0, 1))),
            Section(10, Vec(Body([], [0x20, 0, 0x1a, 0x10, 0])))),
            Assert.Single(result.Pieces).Module);
    }

    // Imported tags and globals come into the piece with the types their imports give; the exports go in before a
    // data count section, which sits between the element and code sections.
    [Fact]
    public void ThePieceImportsImportedTagsAndGlobalsAndTheExportsPrecedeTheDataCount()
    {
        byte[] tag = [.. Name("env"), .. Name("t"), TagKind, 0x00, .. U(1)];
        byte[] global = [.. Name("env"), .. Name("g"), GlobalKind, 0x7e, 0x01];
        var module = Module(
            Types,
            Section(2, Vec(tag, global)),
            Section(3, Vec(U(1), U(0))),
            Section(5, Vec(Limits(1))),
            Section(12, U(0)),
            Section(10, Vec(Body([], [0x00]), Body([], []))));

        var result = Splitter.Split(new(module, [new("p", [1])], NotLoadedFunction: 0));

        Assert.Equal(Module(
            Types,
            Section(2, Vec(tag, global)),
            Section(3, Vec(U(1), U(0))),
            Section(4, Vec(SplitTable(1))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(
                Export("netwasm.split.memory", MemoryKind, 0),
                Export("netwasm.split.table", TableKind, 0),
                Export("netwasm.split.tag0", TagKind, 0),
                Export("netwasm.split.global0", GlobalKind, 0))),
            Section(12, U(0)),
            Section(10, Vec(Body([], [0x00]), StandIn(slot: 0, piece: 0, notLoaded: 0, table: 0, type: 0)))),
            result.MainModule);
        Assert.Equal(Module(
            Types,
            Section(2, Vec(
                [.. Name("netwasm.split.main"), .. Name("table"), TableKind, 0x70, .. Limits(1)],
                [.. Name("netwasm.split.main"), .. Name("memory"), MemoryKind, .. Limits(1)],
                [.. Name("netwasm.split.main"), .. Name("tag0"), TagKind, 0x00, .. U(1)],
                [.. Name("netwasm.split.main"), .. Name("global0"), GlobalKind, 0x7e, 0x01])),
            Section(3, Vec(U(0))),
            Section(9, Vec(Segment(firstSlot: 0, 0))),
            Section(10, Vec(Body([], [])))),
            Assert.Single(result.Pieces).Module);
    }

    // Slots are numbered piece by piece, each piece's functions in index order; a call within a piece stays within it,
    // and a call to another piece's function goes to that function's stand-in in the main module.
    [Fact]
    public void NumbersSlotsPieceByPieceAndImportsAnotherPiecesFunctionAsItsStandIn()
    {
        var module = Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0), U(0))),
            Section(5, Vec(Limits(1))),
            Section(10, Vec(Body([], [0x00]), Body([], []), Body([], [0x10, 1]), Body([], [0x10, 2, 0x10, 1]))));

        var result = Splitter.Split(new(module, [new("a", [1]), new("b", [3, 2, 3])], NotLoadedFunction: 0));

        Assert.Equal(["a: 1 from slot 0", "b: 2, 3 from slot 1"], result.Pieces.Select(Describe));
        Assert.Equal(Module(
            Types,
            Section(3, Vec(U(1), U(0), U(0), U(0))),
            Section(4, Vec(SplitTable(3))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(
                Export("netwasm.split.memory", MemoryKind, 0),
                Export("netwasm.split.table", TableKind, 0),
                Export("netwasm.split.f1", FunctionKind, 1))),
            Section(10, Vec(
                Body([], [0x00]),
                StandIn(slot: 0, piece: 0, notLoaded: 0, table: 0, type: 0),
                StandIn(slot: 1, piece: 1, notLoaded: 0, table: 0, type: 0),
                StandIn(slot: 2, piece: 1, notLoaded: 0, table: 0, type: 0)))),
            result.MainModule);
        // Piece b: f1 imported as 0, f2 and f3 defined as 1 and 2, filling slots 1 and 2.
        Assert.Equal(Module(
            Types,
            Section(2, Vec(
                ImportFunction("netwasm.split.main", "f1", 0),
                [.. Name("netwasm.split.main"), .. Name("table"), TableKind, 0x70, .. Limits(3)],
                [.. Name("netwasm.split.main"), .. Name("memory"), MemoryKind, .. Limits(1)])),
            Section(3, Vec(U(0), U(0))),
            Section(9, Vec(Segment(firstSlot: 1, 1, 2))),
            Section(10, Vec(Body([], [0x10, 0]), Body([], [0x10, 1, 0x10, 0])))),
            result.Pieces[1].Module);
    }

    public static TheoryData<string, byte[], string> KeptBodies => new()
    {
        { "ref.func", [0xd2, 0, 0x1a], "takes a function reference (ref.func)" },
        { "call_indirect", [0x41, 0, 0x11, 0, 0], "uses a table" },
        { "table.get", [0x41, 0, 0x25, 0, 0x1a], "uses a table" },
        { "memory.init", [0x41, 0, 0x41, 0, 0x41, 0, 0xfc, 8, 0, 0], "uses a passive data segment" },
        { "data.drop", [0xfc, 9, 0], "uses a passive data segment" },
        { "elem.drop", [0xfc, 13, 0], "uses an element segment" },
        { "load from memory 1", [0x41, 0, 0x28, 0x42, 1, 0, 0x1a], "uses a memory other than the first" },
    };

    [Theory]
    [MemberData(nameof(KeptBodies))]
    public void KeepsAFunctionThatCannotMoveAndSaysWhy(string instruction, byte[] body, string reason)
    {
        Assert.NotEmpty(instruction);
        var module = Module(
            Types,
            Section(3, Vec(U(1), U(0))),
            Section(5, Vec(Limits(1))),
            Section(10, Vec(Body([], [0x00]), Body([], body))));

        var result = Splitter.Split(new(module, [new("p", [1])], NotLoadedFunction: 0));

        Assert.Equal(new[] { (1u, reason) }, result.Kept);
        Assert.Empty(Assert.Single(result.Pieces).Functions);
        // Nothing moved, so the code section, the module's last, is as it was.
        var code = Section(10, Vec(Body([], [0x00]), Body([], body)));
        Assert.Equal(code, result.MainModule[^code.Length..]);
    }

    [Fact]
    public void KeepsAnExportedFunction()
    {
        var module = Module(
            Types,
            Section(3, Vec(U(1), U(0))),
            Section(5, Vec(Limits(1))),
            Section(7, Vec(Export("main", FunctionKind, 1))),
            Section(10, Vec(Body([], [0x00]), Body([], []))));

        var result = Splitter.Split(new(module, [new("p", [1])], NotLoadedFunction: 0));

        Assert.Equal(new[] { (1u, "exported or started") }, result.Kept);
    }

    public static TheoryData<string, byte[], uint[][], uint, string> Rejected => new()
    {
        { "imported function", Module(Types, Section(2, Vec(ImportFunction("host", "h", 1))), Section(3, Vec(U(0))), Section(5, Vec(Limits(1))), Section(10, Vec(Body([], [0x00])))),
            [[0]], 1, "function 0 is not defined by the module, so it cannot move" },
        { "past the last function", OneMemory(), [[2]], 0, "function 2 is not defined by the module, so it cannot move" },
        { "two pieces", OneMemory(), [[1], [1]], 0, "function 1 is asked for by two pieces" },
        { "no memory", Module(Types, Section(3, Vec(U(1), U(0))), Section(10, Vec(Body([], [0x00]), Body([], [])))),
            [[1]], 0, "code splitting needs a module with exactly one memory" },
        { "two memories", Module(Types, Section(2, Vec(ImportMemory("env", "memory", 1))), Section(3, Vec(U(1), U(0))), Section(5, Vec(Limits(1))), Section(10, Vec(Body([], [0x00]), Body([], [])))),
            [[1]], 0, "code splitting needs a module with exactly one memory" },
        { "thrower past the last function", OneMemory(), [[1]], 2, "code splitting's not-loaded function is outside the module" },
        { "typed references", Module(Section(1, Vec(FuncType([], []), [0x60, 1, 0x64, 0x00, 0])), Section(3, Vec(U(1), U(0))), Section(5, Vec(Limits(1))), Section(10, Vec(Body([], [0x00]), Body([], [])))),
            [[1]], 0, "a core module uses typed references, which the merger does not renumber" },
    };

    [Theory]
    [MemberData(nameof(Rejected))]
    public void RejectsARequestItCannotCut(string request, byte[] module, uint[][] pieces, uint notLoaded, string message)
    {
        Assert.NotEmpty(request);
        var split = new WasmSplitRequest(module, [.. pieces.Select((functions, index) => new WasmSplitPieceRequest($"p{index}", [.. functions]))], notLoaded);

        var exception = Assert.Throws<CompilerException>(() => Splitter.Split(split));

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsANullRequest()
    {
        Assert.Throws<ArgumentNullException>(() => Splitter.Split(null!));
        Assert.Throws<ArgumentNullException>(() => Splitter.Split(new(null!, [], 0)));
    }

    private static string Describe(WasmSplitPiece piece) => $"{piece.Name}: {string.Join(", ", piece.Functions)} from slot {piece.FirstSlot}";

    // f0 (i32) -> () and f1 () -> (), one memory.
    private static byte[] OneMemory() => Module(
        Types,
        Section(3, Vec(U(1), U(0))),
        Section(5, Vec(Limits(1))),
        Section(10, Vec(Body([], [0x00]), Body([], []))));

    // The split table: funcref, its minimum and maximum both the number of slots.
    private static byte[] SplitTable(uint slots) => [0x70, 0x01, .. U(slots), .. U(slots)];

    // A piece's element segment: active, table 0, at its first slot, its own functions by local index.
    private static byte[] Segment(uint firstSlot, params uint[] functions) =>
        [0x00, 0x41, .. S(firstSlot), 0x0b, .. Vec([.. functions.Select(U)])];

    // A moved function's stand-in: if its slot is empty, call the not-loaded function with its piece's number; then
    // forward its parameters through the split table.
    // if (table[slot] == null) { not_loaded(piece); unreachable } return call_indirect(table[slot], parameters...)
    private static byte[] StandIn(uint slot, uint piece, uint notLoaded, uint table, uint type, uint parameters = 0) => Body([],
        [0x41, .. S(slot), 0x25, .. U(table), 0xd1, 0x04, 0x40, 0x41, .. S(piece), 0x10, .. U(notLoaded), 0x00, 0x0b],
        [.. Enumerable.Range(0, (int)parameters).SelectMany(parameter => (byte[])[0x20, .. U((uint)parameter)])],
        [0x41, .. S(slot), 0x11, .. U(type), .. U(table)]);
}
