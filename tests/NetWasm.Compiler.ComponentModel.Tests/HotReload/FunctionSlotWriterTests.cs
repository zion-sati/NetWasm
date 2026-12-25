// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

// The slot writer renumbers nothing: a function's slot is its index, its callers go through the table, and a host that
// entered it by name or as the start function enters a forwarder. Each test compares the exact module.
public sealed class FunctionSlotWriterTests
{
    private const byte FunctionKind = 0, TableKind = 1, MemoryKind = 2, GlobalKind = 3, TagKind = 4;

    private static readonly IFunctionSlotWriter Writer = FunctionSlotWriterFactory.Create();

    // () -> () and (i32) -> ().
    private static readonly byte[] Types = Section(1, Vec(FuncType([], []), FuncType([0x7f], [])));

    private static byte[] Reloading(uint tables = 0) =>
        [.. Export("netwasm.hotreload.table", TableKind, tables), .. Export("netwasm.hotreload.memory", MemoryKind, 0)];

    private static byte[] Slots(uint table, uint functions) =>
        [0x02, .. U(table), 0x41, 0x00, 0x0b, 0x00, .. U(functions), .. Enumerable.Range(0, (int)functions).SelectMany(index => U((uint)index))];

    [Fact]
    public void SlottedFunctionsAreCalledThroughATableOfEveryFunctionAndEnteredThroughForwarders()
    {
        // An import, then f1 (exported and slotted) calling f2 (slotted, one parameter) and the import.
        var module = Module(
            Types,
            Section(2, Vec(ImportFunction("env", "log", 0), ImportMemory("env", "memory", 1))),
            Section(3, Vec(U(0), U(1))),
            Section(7, Vec(Export("run", FunctionKind, 1), Export("again", FunctionKind, 1), Export("log", FunctionKind, 0),
                Export("memory", MemoryKind, 0))),
            Section(10, Vec(Body([], [0x41, 7], [0x10, 2], [0x10, 0]), Body([], []))),
            Custom("name", [1, 2, 3]));

        Assert.Equal(Module(
            Types,
            Section(2, Vec(ImportFunction("env", "log", 0), ImportMemory("env", "memory", 1))),
            Section(3, Vec(U(0), U(1), U(0))),
            Section(4, Vec(FuncrefTable(3))),
            Section(7, [.. U(6), .. Export("run", FunctionKind, 3), .. Export("again", FunctionKind, 3),
                .. Export("log", FunctionKind, 0), .. Export("memory", MemoryKind, 0), .. Reloading()]),
            Section(9, Vec(Slots(0, 3))),
            Section(10, Vec(
                Body([], [0x41, 7], [0x41, 2], [0x11, 1, 0], [0x10, 0]),
                Body([], []),
                // The forwarder of f1, which takes no parameter.
                Body([], [0x41, 1], [0x11, 0, 0]))),
            Custom("name", [1, 2, 3])),
            Writer.Write(new(module, [1, 2], 0)));
    }

    [Fact]
    public void TheStartFunctionATailCallAndAModulesOwnTableTagAndGlobal()
    {
        // f0 is the start function and slotted; f1 takes a parameter, is exported and slotted, and is tail called.
        var module = Module(
            Types,
            Section(3, Vec(U(0), U(1))),
            Section(4, Vec(FuncrefTable(2))),
            Section(5, Vec(Limits(1))),
            Section(13, Vec([0x00, 0x01])),
            Section(6, Vec(I32Global(5))),
            Section(7, Vec(Export("take", FunctionKind, 1))),
            Section(8, U(0)),
            Section(10, Vec(Body([], [0x41, 7], [0x12, 1]), Body([], []))));

        Assert.Equal(Module(
            Types,
            Section(3, Vec(U(0), U(1), U(0), U(1))),
            Section(4, Vec(FuncrefTable(2), FuncrefTable(2))),
            Section(5, Vec(Limits(1))),
            Section(13, Vec([0x00, 0x01])),
            Section(6, Vec(I32Global(5))),
            Section(7, [.. U(5), .. Export("take", FunctionKind, 3), .. Reloading(1),
                .. Export("netwasm.hotreload.tag0", TagKind, 0), .. Export("netwasm.hotreload.global0", GlobalKind, 0)]),
            Section(8, U(2)),
            Section(9, Vec(Slots(1, 2))),
            Section(10, Vec(
                Body([], [0x41, 7], [0x41, 1], [0x13, 1, 1]),
                Body([], []),
                Body([], [0x41, 0], [0x11, 0, 1]),
                Body([], [0x20, 0], [0x41, 1], [0x11, 1, 1])))),
            Writer.Write(new(module, [0, 1], 0)));
    }

    // Null until a patch fills them, and in the element segment only the module's own.
    [Fact]
    public void TheTableHasEmptySlotsForThePatchesFunctions()
    {
        var types = Section(1, Vec(FuncType([], [])));
        var imports = Section(2, Vec(ImportFunction("env", "log", 0), ImportMemory("env", "memory", 1)));

        Assert.Equal(
            Module(types, imports, Section(4, Vec(FuncrefTable(301))), Section(7, [.. U(2), .. Reloading()]), Section(9, Vec(Slots(0, 1)))),
            Writer.Write(new(Module(types, imports), [], 300)));
    }

    // Without a slotted function the bodies, exports and start are the module's; the table is still there for a patch's
    // functions. A module of imports alone has no code, so the added sections end it.
    [Fact]
    public void AModuleWithNothingSlottedStillExportsItsTable()
    {
        var types = Section(1, Vec(FuncType([], [])));
        var imports = Section(2, Vec(ImportFunction("env", "log", 0), ImportMemory("env", "memory", 1)));

        Assert.Equal(
            Module(types, imports, Section(4, Vec(FuncrefTable(1))), Section(7, [.. U(2), .. Reloading()]), Section(9, Vec(Slots(0, 1)))),
            Writer.Write(new(Module(types, imports), [], 0)));
        Assert.Equal(
            Module(types, imports, Section(4, Vec(FuncrefTable(1))), Section(7, [.. U(2), .. Reloading()]), Section(8, U(0)),
                Section(9, Vec(Slots(0, 1))), Section(12, U(0))),
            Writer.Write(new(Module(types, imports, Section(8, U(0)), Section(12, U(0))), [], 0)));
    }

    [Fact]
    public void AModuleItCannotSlotFailsNamingWhy()
    {
        var functions = Section(3, Vec(U(0), U(0)));
        var memory = Section(5, Vec(Limits(1)));
        var bodies = Section(10, Vec(Body([], [0x10, 1]), Body([], [])));
        var plain = Module(Types, functions, memory, bodies);

        Assert.Equal("function 2 is not defined by the module, so a patch cannot replace it", Failure(plain, 2));
        Assert.Equal("function 0 is not defined by the module, so a patch cannot replace it",
            Failure(Module(Types, Section(2, Vec(ImportFunction("env", "log", 0))), functions, memory, bodies), 0));
        Assert.Equal("a hot-reload build needs a module with exactly one memory", Failure(Module(Types, functions, bodies), 1));
        Assert.Equal("a hot-reload build needs a module that fills no table of its own", Failure(Module(
            Types, functions, Section(4, Vec(FuncrefTable(1))), memory, Section(9, Vec([0x00, 0x41, 0x00, 0x0b, 1, 0])), bodies), 1));
        Assert.Equal("a hot-reload build cannot replace function 1, whose reference the module takes", Failure(Module(
            Types, functions, memory, Section(10, Vec(Body([], [0xd2, 1], [0x1a]), Body([], [])))), 1));
        Assert.Equal("a core module uses typed references, which the merger does not renumber", Failure(Module(
            Section(1, Vec(FuncType([], []), [0x60, 1, 0x64, 0x00, 0])), functions, memory, bodies), 1));
        // The reference of a function no patch replaces is left alone.
        var referencing = Module(Types, functions, memory, Section(10, Vec(Body([], [0xd2, 0], [0x1a]), Body([], []))));
        Assert.NotEmpty(Writer.Write(new(referencing, [1], 0)));

        static string Failure(byte[] module, int function) =>
            Assert.Throws<CompilerException>(() => Writer.Write(new(module, [function], 0))).Diagnostic.Message;
    }

    [Fact]
    public void NullsAreRefused()
    {
        var planner = new FunctionSlotPlanner();
        Assert.Throws<ArgumentNullException>("request", () => Writer.Write(null!));
        Assert.Throws<ArgumentNullException>("request.Module", () => Writer.Write(new(null!, [], 0)));
        Assert.Throws<ArgumentNullException>("calls", () => new FunctionSlotWriter(planner, null!, new SlotForwarderWriter()));
        Assert.Throws<ArgumentNullException>("planner", () => new FunctionSlotWriter(null!, new SlottedCallRewriter(), new SlotForwarderWriter()));
        Assert.Throws<ArgumentNullException>("module", () => planner.Plan(null!, [], 0));
        Assert.Throws<ArgumentNullException>("forwarders", () => new FunctionSlotWriter(planner, new SlottedCallRewriter(), null!));
        var calls = new SlottedCalls(new Dictionary<uint, uint>(), 0);
        var module = Merging();
        Assert.Throws<ArgumentNullException>("module", () => new SlottedCallRewriter().Rewrite(null!, default, calls, new()));
        Assert.Throws<ArgumentNullException>("calls", () => new SlottedCallRewriter().Rewrite([], default, null!, new()));
        Assert.Throws<ArgumentNullException>("code", () => new SlottedCallRewriter().Rewrite([], default, calls, null!));
        Assert.Throws<ArgumentNullException>("module", () => new SlotForwarderWriter().Write(null!, 0, calls, new()));
        Assert.Throws<ArgumentNullException>("calls", () => new SlotForwarderWriter().Write(module, 0, null!, new()));
        Assert.Throws<ArgumentNullException>("code", () => new SlotForwarderWriter().Write(module, 0, calls, null!));

        static NetWasm.Compiler.ComponentModel.Merging.WasmMergeModule Merging() =>
            NetWasm.Compiler.ComponentModel.Merging.WasmMergeModule.Parse(new("empty", Module()));
    }
}
