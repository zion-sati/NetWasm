// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

// A patch imports what the running build exports for it and keeps the application module's type, tag and global indices;
// its bodies call every function through its slot. Each test compares the exact module.
public sealed class PatchModuleWriterTests
{
    private const byte TableKind = 1, MemoryKind = 2, GlobalKind = 3, TagKind = 4;

    private static readonly IPatchModuleWriter Writer = PatchModuleWriterFactory.Create();

    // () -> () and (i32) -> ().
    private static readonly byte[] Types = Section(1, Vec(FuncType([], []), FuncType([0x7f], [])));
    private static readonly byte[] Memory = Section(5, Vec(Limits(1)));

    private static byte[] Import(string name, byte kind, params byte[] type) =>
        [.. Name("netwasm.hotreload"), .. Name("netwasm.hotreload." + name), kind, .. type];

    [Fact]
    public void AnEditsFunctionsFillTheirSlotsAndCallThroughThem()
    {
        // An imported function, tag and global, a tag and global of its own, and f1 to f3, of which an edit wrote f1 and f3.
        var module = Module(
            Types,
            Section(2, Vec(ImportFunction("env", "log", 0), ImportMemory("env", "memory", 1),
                [.. Name("env"), .. Name("tag"), TagKind, 0x00, 0x01], [.. Name("env"), .. Name("global"), GlobalKind, 0x7e, 0x00])),
            Section(3, Vec(U(0), U(1), U(1))),
            Section(13, Vec([0x00, 0x00])),
            Section(6, Vec(I32Global(5))),
            Section(10, Vec(Body([], [0x41, 7], [0x10, 2], [0x10, 0]), Body([], []), Body([], [0x20, 0], [0x12, 3]))));

        Assert.Equal(Module(
            Types,
            Section(2, Vec(
                Import("table", TableKind, 0x70, 0x00, 4), Import("memory", MemoryKind, 0x00, 0),
                Import("tag0", TagKind, 0x00, 1), Import("tag1", TagKind, 0x00, 0),
                Import("global0", GlobalKind, 0x7e, 0x00), Import("global1", GlobalKind, I32Global(5)[..2]))),
            Section(3, Vec(U(0), U(1))),
            Section(9, Vec([0x00, 0x41, 1, 0x0b, 1, 0], [0x00, 0x41, 3, 0x0b, 1, 1])),
            Section(10, Vec(
                Body([], [0x41, 7], [0x41, 2], [0x11, 1, 0], [0x41, 0], [0x11, 0, 0]),
                Body([], [0x20, 0], [0x41, 3], [0x13, 1, 0]))),
            Section(11, Vec([0x00, 0x41, 0xc0, 0x00, 0x0b, 2, 8, 9]))),
            Writer.Write(new(module, [1, 3], [new(64, [8, 9])])));
    }

    // f1, which an edit wrote, and the start function: it names two symbols through f0's slot, in either address width, and
    // clears their names.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APatchNamesItsSymbolsAsItStarts(bool memory64)
    {
        var types = Section(1, Vec(FuncType([0x7f, memory64 ? (byte)0x7e : (byte)0x7f, 0x7f], []), FuncType([], [])));
        var address = memory64 ? (byte)0x42 : (byte)0x41;
        var module = Module(types, Section(2, Vec(ImportFunction("runtime", "rename", 0))), Section(3, Vec(U(1))),
            Section(5, Vec([memory64 ? (byte)0x04 : (byte)0x00, 1])), Section(10, Vec(Body([], []))));

        Assert.Equal(Module(
            Section(1, Vec(FuncType([0x7f, memory64 ? (byte)0x7e : (byte)0x7f, 0x7f], []), FuncType([], []), FuncType([], []))),
            Section(2, Vec(Import("table", TableKind, 0x70, 0x00, 2), Import("memory", MemoryKind, memory64 ? (byte)0x04 : (byte)0x00, 0))),
            Section(3, Vec(U(1), U(2))),
            Section(8, U(1)),
            Section(9, Vec([0x00, 0x41, 1, 0x0b, 1, 0])),
            Section(10, Vec(Body([], []), Body([],
                [0x41, 5], [address, 8], [0x41, 3], [0x41, 0], [0x11, 0, 0], [0x41, 6], [address, 14], [0x41, 1], [0x41, 0], [0x11, 0, 0],
                [address, 8], [0x41, 0], [address, 6], [0xfc, 11, 0], [address, 14], [0x41, 0], [address, 2], [0xfc, 11, 0]))),
            Section(11, Vec([0x00, address, 4, 0x0b, 1, 9], [0x00, address, 8, 0x0b, 6, 1, 2, 3, 4, 5, 6], [0x00, address, 14, 0x0b, 2, 7, 8]))),
            Writer.Write(new(module, [1], [new(4, [9])])
            {
                StartCalls = [new(0, [new(5), new(8, IsAddress: true), new(3)]), new(0, [new(6), new(14, IsAddress: true), new(1)])],
                StartData = [new(8, [1, 2, 3, 4, 5, 6]), new(14, [7, 8])],
            }));
    }

    // Lines that moved change no function.
    [Fact]
    public void APatchMayOnlyCall() => Assert.Equal(
        Module(Section(1, Vec(FuncType([], []), FuncType([0x7f], []), FuncType([], []))),
            Section(2, Vec(Import("table", TableKind, 0x70, 0x00, 1), Import("memory", MemoryKind, 0x00, 0))),
            Section(3, Vec(U(2))), Section(8, U(0)),
            Section(10, Vec(Body([], [0x41, 1], [0x41, 2], [0x41, 3], [0x41, 0], [0x11, 0, 0])))),
        Writer.Write(new(Module(Types, Section(3, Vec(U(0))), Memory, Section(10, Vec(Body([], [])))), [], []) { StartCalls = [new(0, [new(1), new(2), new(3)])] }));

    // An edit that only drops code changes no function and adds no data; the patch still names the build it is for.
    [Fact]
    public void AnEditThatWroteNothingHasAPatchOfImports() => Assert.Equal(
        Module(Types, Section(2, Vec(Import("table", TableKind, 0x70, 0x00, 1), Import("memory", MemoryKind, 0x04, 0)))),
        Writer.Write(new(Module(Types, Section(3, Vec(U(0))), Section(5, Vec([0x04, 1])), Section(10, Vec(Body([], [])))), [], [])));

    [Fact]
    public void AModuleItCannotPatchFailsNamingWhy()
    {
        var functions = Section(3, Vec(U(0)));
        var bodies = Section(10, Vec(Body([], [])));

        Assert.Equal("a hot-reload patch names a function its module does not define", Failure(Module(Types, functions, Memory, bodies), 1));
        Assert.Equal("a hot-reload patch names a function its module does not define", Failure(
            Module(Types, Section(2, Vec(ImportFunction("env", "log", 0))), functions, Memory, bodies), 0));
        Assert.Equal("a hot-reload patch needs a module without a table of its own",
            Failure(Module(Types, functions, Section(4, Vec(FuncrefTable(1))), Memory, bodies), 0));
        Assert.Equal("a hot-reload build needs a module that counts no data segments",
            Failure(Module(Types, functions, Memory, Section(12, U(0)), bodies), 0));
        Assert.Equal("a hot-reload build needs a module with exactly one memory", Failure(Module(Types, functions, bodies), 0));
        Assert.Equal("a hot-reload build cannot replace function 0, whose reference the module takes",
            Failure(Module(Types, functions, Memory, Section(10, Vec(Body([], [0xd2, 0], [0x1a])))), 0));
        Assert.Equal("a core module uses typed references, which the merger does not renumber",
            Failure(Module(Section(1, Vec([0x60, 1, 0x64, 0x00, 0])), functions, Memory, bodies), 0));

        static string Failure(byte[] module, int function) =>
            Assert.Throws<CompilerException>(() => Writer.Write(new(module, [function], []))).Diagnostic.Message;
    }

    [Fact]
    public void NullsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("request", () => Writer.Write(null!));
        Assert.Throws<ArgumentNullException>("request.Module", () => Writer.Write(new(null!, [], [])));
        Assert.Throws<ArgumentNullException>("calls", () => new PatchModuleWriter(null!, new StaticDataWriter(), new PatchStartWriter()));
        Assert.Throws<ArgumentNullException>("data", () => new PatchModuleWriter(new SlottedCallRewriter(), null!, new PatchStartWriter()));
        Assert.Throws<ArgumentNullException>("starts", () => new PatchModuleWriter(new SlottedCallRewriter(), new StaticDataWriter(), null!));
        Assert.Throws<ArgumentNullException>("slots", () => new PatchStartWriter().Write([], [], null!, false, new()));
        Assert.Throws<ArgumentNullException>("code", () => new PatchStartWriter().Write([], [], new(new Dictionary<uint, uint>(), 0), false, null!));
    }
}
