// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Splitting;

/// <summary>One lazily loaded piece to cut from a module: its name and the defined functions it takes.</summary>
public sealed record WasmSplitPieceRequest(string Name, ImmutableArray<uint> Functions);

/// <summary>
/// What to cut from a compiled application module. Functions are absolute indices of the module's function space.
/// <see cref="NotLoadedFunction"/> is a function of type <c>(i32) -> ()</c> that a stand-in calls with its piece's
/// number when the piece is not linked yet; the host names the piece, and the stand-in then traps, so an early call
/// never reaches an empty table slot and nothing of the program runs after it.
/// </summary>
public sealed record WasmSplitRequest(byte[] Module, ImmutableArray<WasmSplitPieceRequest> Pieces, uint NotLoadedFunction);

/// <summary>A piece module and the functions of the main module it took.</summary>
public sealed record WasmSplitPiece(string Name, byte[] Module, ImmutableArray<uint> Functions, int FirstSlot);

/// <summary>
/// The main module, whose moved functions are stand-ins that call through the split table, and the pieces, which import
/// the main module's memory, table, tags, globals and the functions they call, and fill their slots of the table when
/// they are instantiated. A function that cannot move (it is exported, started, takes a function's reference, or uses
/// a table, data or element segment directly) stays in the main module; <see cref="Kept"/> names each.
/// </summary>
public sealed record WasmSplitResult(byte[] MainModule, ImmutableArray<WasmSplitPiece> Pieces)
{
    public ImmutableArray<(uint Function, string Reason)> Kept { get; init; } = [];
}

public interface IWasmModuleSplitter
{
    /// <summary>Cuts the request's pieces from its module.</summary>
    WasmSplitResult Split(WasmSplitRequest request);
}

/// <summary>
/// Cuts a core module into a main module and lazily loaded pieces without renumbering the main module: every function
/// keeps its index, so a call, and a function's index held as a value (a delegate's, a function pointer's), still
/// names the same function. A moved function's index names its stand-in, which forwards its arguments through the
/// exported funcref table <see cref="TableExport"/> to the piece's function once the piece fills its slot.
/// </summary>
public sealed class WasmModuleSplitter : IWasmModuleSplitter
{
    public const string ExportPrefix = "netwasm.split.";
    public const string ImportModule = "netwasm.split.main";
    public const string TableExport = ExportPrefix + "table";

    private const byte FunctionKind = 0, TableKind = 1, MemoryKind = 2, GlobalKind = 3, TagKind = 4;

    // The instructions and types a stand-in, the split table and the piece's element segment are written with.
    private const byte Unreachable = 0x00, If = 0x04, End = 0x0b, Call = 0x10, CallIndirect = 0x11, LocalGet = 0x20, TableGet = 0x25,
        I32Constant = 0x41, RefIsNull = 0xd1, EmptyBlockType = 0x40, FuncReference = 0x70;
    private const byte LimitsMinimumOnly = 0x00, LimitsMinimumAndMaximum = 0x01;

    public WasmSplitResult Split(WasmSplitRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Module);
        var module = WasmMergeModule.Parse(new WasmMergeInput("application", request.Module));
        if (module.UsesTypedReferences) throw WasmMergeRead.TypedReferences();
        var bytes = request.Module;
        var importedFunctions = (uint)module.ImportsOfKind[FunctionKind].Count;
        var functionCount = importedFunctions + (uint)module.Functions.Count;
        if (module.ImportsOfKind[MemoryKind].Count + module.Memories.Count != 1)
            throw WasmMergeRead.Invalid("code splitting needs a module with exactly one memory");

        var exported = module.Exports.Where(export => export.Kind == FunctionKind).Select(export => export.Index).ToHashSet();
        if (module.Start is { } start) exported.Add(start);
        if (request.NotLoadedFunction >= functionCount)
            throw WasmMergeRead.Invalid("code splitting's not-loaded function is outside the module");
        exported.Add(request.NotLoadedFunction);
        var kept = ImmutableArray.CreateBuilder<(uint, string)>();
        var owner = new Dictionary<uint, int>();
        var references = new Dictionary<uint, BodyReferences>();
        for (var piece = 0; piece < request.Pieces.Length; piece++)
        {
            foreach (var function in request.Pieces[piece].Functions.Distinct().Order())
            {
                if (function < importedFunctions || function >= functionCount)
                    throw WasmMergeRead.Invalid($"function {function} is not defined by the module, so it cannot move");
                if (owner.ContainsKey(function))
                    throw WasmMergeRead.Invalid($"function {function} is asked for by two pieces");
                if (exported.Contains(function))
                {
                    kept.Add((function, "exported or started"));
                    continue;
                }
                var observed = Observe(module, bytes, function - importedFunctions);
                if (observed.Unsupported is { } reason)
                {
                    kept.Add((function, reason));
                    continue;
                }
                owner.Add(function, piece);
                references.Add(function, observed);
            }
        }

        // Each piece's slots, in piece order, each piece's functions in index order.
        var slots = new Dictionary<uint, int>();
        var firstSlots = new int[request.Pieces.Length];
        var pieceFunctions = new List<uint>[request.Pieces.Length];
        for (var piece = 0; piece < request.Pieces.Length; piece++) pieceFunctions[piece] = [];
        foreach (var (function, piece) in owner) pieceFunctions[piece].Add(function);
        var slot = 0;
        for (var piece = 0; piece < request.Pieces.Length; piece++)
        {
            firstSlots[piece] = slot;
            pieceFunctions[piece].Sort();
            foreach (var function in pieceFunctions[piece]) slots.Add(function, slot++);
        }
        var tableIndex = (uint)(module.ImportsOfKind[TableKind].Count + module.Tables.Count);

        // What the pieces import of the main module: every function a moved body calls that does not move with it.
        var calledFromPieces = new SortedSet<uint>();
        for (var piece = 0; piece < request.Pieces.Length; piece++)
        {
            foreach (var function in pieceFunctions[piece])
            {
                foreach (var callee in references[function].Functions)
                {
                    if (!owner.TryGetValue(callee, out var calleePiece) || calleePiece != piece)
                        calledFromPieces.Add(callee);
                }
            }
        }

        var main = WriteMain(module, bytes, slots, owner, tableIndex, slot, calledFromPieces, request.NotLoadedFunction);
        // One function index map for every piece: each piece fills only its own entries and clears them after.
        var map = new int[module.ImportsOfKind[FunctionKind].Count + module.Functions.Count];
        Array.Fill(map, -1);
        var pieces = ImmutableArray.CreateBuilder<WasmSplitPiece>();
        for (var piece = 0; piece < request.Pieces.Length; piece++)
        {
            pieces.Add(new WasmSplitPiece(
                request.Pieces[piece].Name,
                WritePiece(module, bytes, pieceFunctions[piece], references, firstSlots[piece], slot, map),
                [.. pieceFunctions[piece]],
                firstSlots[piece]));
        }
        return new WasmSplitResult(main, pieces.ToImmutable()) { Kept = kept.ToImmutable() };
    }

    private sealed class BodyReferences : IWasmIndexObserver
    {
        public SortedSet<uint> Functions { get; } = [];
        public string? Unsupported { get; private set; }

        public void Function(uint index, bool reference)
        {
            if (reference) Unsupported ??= "takes a function reference (ref.func)";
            Functions.Add(index);
        }

        public void Index(WasmIndexSpace space, uint index)
        {
            switch (space)
            {
                case WasmIndexSpace.Table:
                    Unsupported ??= "uses a table";
                    break;
                case WasmIndexSpace.Data:
                    Unsupported ??= "uses a passive data segment";
                    break;
                case WasmIndexSpace.Element:
                    Unsupported ??= "uses an element segment";
                    break;
                case WasmIndexSpace.Memory when index != 0:
                    Unsupported ??= "uses a memory other than the first";
                    break;
            }
        }
    }

    private static BodyReferences Observe(WasmMergeModule module, byte[] bytes, uint defined)
    {
        var observer = new BodyReferences();
        var body = module.Bodies[(int)defined];
        WasmExpressionRemapper.Observe(bytes, body.Start, body.Length, observer);
        return observer;
    }

    private static uint FunctionType(WasmMergeModule module, uint function)
    {
        var imported = (uint)module.ImportsOfKind[FunctionKind].Count;
        return function < imported
            ? module.Imports[module.ImportsOfKind[FunctionKind][(int)function]].Type
            : module.Functions[(int)(function - imported)];
    }

    private static (uint Parameters, uint Results) Arity(WasmMergeModule module, byte[] bytes, uint type)
    {
        var at = module.Types[(int)type].Start + 1;
        var parameters = WasmMergeRead.Unsigned(bytes, ref at);
        for (var index = 0u; index < parameters; index++) WasmMergeRead.ValueType(bytes, ref at);
        return (parameters, WasmMergeRead.Unsigned(bytes, ref at));
    }

    // The main module: its sections as they are, with the split table added to the table section, exports added for
    // what the pieces import, and each moved function's body replaced by its stand-in.
    private static byte[] WriteMain(WasmMergeModule module, byte[] bytes, Dictionary<uint, int> slots,
        Dictionary<uint, int> owner, uint tableIndex, int tableSize, SortedSet<uint> calledFromPieces, uint notLoaded)
    {
        var output = new WasmMergeSink(bytes.Length + 1024);
        output.Write(WasmBinaryFormat.Header);
        var wroteTable = false;
        var wroteExports = false;
        var at = WasmBinaryFormat.Header.Length;
        while (at < bytes.Length)
        {
            var sectionStart = at;
            var id = WasmMergeRead.Byte(bytes, ref at);
            var size = WasmMergeRead.Unsigned(bytes, ref at);
            var payloadStart = at;
            at += (int)size;
            // The table section follows the function section; the export section precedes start, element, data count,
            // code and data.
            if (!wroteTable && id != 0 && Order(id) > Order(4))
            {
                output.Section(4, TableSection(module, bytes, tableSize));
                wroteTable = true;
            }
            if (!wroteExports && id != 0 && Order(id) > Order(7))
            {
                output.Section(7, ExportSection(module, tableIndex, calledFromPieces));
                wroteExports = true;
            }
            switch (id)
            {
                case 4:
                    output.Section(4, TableSection(module, bytes, tableSize));
                    wroteTable = true;
                    break;
                case 7:
                    output.Section(7, ExportSection(module, tableIndex, calledFromPieces));
                    wroteExports = true;
                    break;
                case 10:
                    output.Section(10, CodeSection(module, bytes, slots, owner, tableIndex, notLoaded));
                    break;
                default:
                    output.Write(bytes.AsSpan(sectionStart, payloadStart + (int)size - sectionStart));
                    break;
            }
        }
        return output.ToArray();
    }

    // Where a section goes among the others: the tag section (13) sits between memory and global, data count (12)
    // between element and code.
    private static int Order(byte id) => id switch
    {
        13 => 55,
        12 => 95,
        _ => id * 10,
    };

    private static WasmMergeSink TableSection(WasmMergeModule module, byte[] bytes, int size)
    {
        var payload = new WasmMergeSink();
        payload.Unsigned((uint)module.Tables.Count + 1);
        foreach (var table in module.Tables) payload.Write(bytes.AsSpan(table.Start, table.Length));
        TableType(payload, size);
        return payload;
    }

    private static void TableType(WasmMergeSink sink, int size)
    {
        sink.Byte(FuncReference);
        sink.Byte(LimitsMinimumAndMaximum);
        sink.Unsigned((uint)size);
        sink.Unsigned((uint)size);
    }

    private static WasmMergeSink ExportSection(WasmMergeModule module, uint tableIndex, SortedSet<uint> functions)
    {
        var tagCount = module.ImportsOfKind[TagKind].Count + module.Tags.Count;
        var globalCount = module.ImportsOfKind[GlobalKind].Count + module.Globals.Count;
        var payload = new WasmMergeSink();
        payload.Unsigned((uint)(module.Exports.Count + 2 + tagCount + globalCount + functions.Count));
        foreach (var export in module.Exports)
        {
            payload.Name(export.Name);
            payload.Byte(export.Kind);
            payload.Unsigned(export.Index);
        }
        Export(payload, "memory", MemoryKind, 0);
        Export(payload, "table", TableKind, tableIndex);
        for (var tag = 0u; tag < tagCount; tag++) Export(payload, "tag" + tag, TagKind, tag);
        for (var global = 0u; global < globalCount; global++) Export(payload, "global" + global, GlobalKind, global);
        foreach (var function in functions) Export(payload, FunctionName(function), FunctionKind, function);
        return payload;
    }

    public static string FunctionName(uint function) => "f" + function.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static void Export(WasmMergeSink payload, string name, byte kind, uint index)
    {
        payload.Name(ExportPrefix + name);
        payload.Byte(kind);
        payload.Unsigned(index);
    }

    private static WasmMergeSink CodeSection(WasmMergeModule module, byte[] bytes, Dictionary<uint, int> slots,
        Dictionary<uint, int> owner, uint tableIndex, uint notLoaded)
    {
        var imported = (uint)module.ImportsOfKind[FunctionKind].Count;
        var payload = new WasmMergeSink(bytes.Length);
        var body = new WasmMergeSink();
        payload.Unsigned((uint)module.Bodies.Count);
        for (var defined = 0; defined < module.Bodies.Count; defined++)
        {
            var function = imported + (uint)defined;
            if (!slots.TryGetValue(function, out var slot))
            {
                var range = module.Bodies[defined];
                payload.Unsigned((uint)range.Length);
                payload.Write(bytes.AsSpan(range.Start, range.Length));
                continue;
            }
            var type = module.Functions[defined];
            var (parameters, _) = Arity(module, bytes, type);
            body.Clear();
            body.Unsigned(0);
            // if (table[slot] == null) { not_loaded(piece); unreachable }
            I32(body, slot);
            body.Byte(TableGet);
            body.Unsigned(tableIndex);
            body.Byte(RefIsNull);
            body.Byte(If);
            body.Byte(EmptyBlockType);
            I32(body, owner[function]);
            body.Byte(Call);
            body.Unsigned(notLoaded);
            body.Byte(Unreachable);
            body.Byte(End);
            // return call_indirect(table[slot], parameters...);
            for (var parameter = 0u; parameter < parameters; parameter++)
            {
                body.Byte(LocalGet);
                body.Unsigned(parameter);
            }
            I32(body, slot);
            body.Byte(CallIndirect);
            body.Unsigned(type);
            body.Unsigned(tableIndex);
            body.Byte(End);
            payload.Unsigned((uint)body.Length);
            payload.Write(body.Written);
        }
        return payload;
    }

    private static void I32(WasmMergeSink sink, int value)
    {
        sink.Byte(I32Constant);
        // A non-negative signed LEB128.
        sink.Signed((uint)value);
    }

    private static byte[] WritePiece(WasmMergeModule module, byte[] bytes, List<uint> functions,
        Dictionary<uint, BodyReferences> references, int firstSlot, int tableSize, int[] map)
    {
        var local = functions.Select((function, index) => (function, index)).ToDictionary(pair => pair.function, pair => pair.index);
        var imports = new SortedSet<uint>();
        foreach (var function in functions)
        {
            foreach (var callee in references[function].Functions)
            {
                if (!local.ContainsKey(callee)) imports.Add(callee);
            }
        }
        var importedFunctionIndex = imports.Select((function, index) => (function, index))
            .ToDictionary(pair => pair.function, pair => pair.index);
        foreach (var (function, index) in importedFunctionIndex) map[function] = index;
        foreach (var (function, index) in local) map[function] = imports.Count + index;

        var output = new WasmMergeSink(1024);
        output.Write(WasmBinaryFormat.Header);

        // The types, all of them, so every type index means what it means in the main module.
        var types = new WasmMergeSink();
        types.Unsigned((uint)module.Types.Count);
        foreach (var type in module.Types) types.Write(bytes.AsSpan(type.Start, type.Length));
        output.Section(1, types);

        var importSection = new WasmMergeSink();
        var tagCount = module.ImportsOfKind[TagKind].Count + module.Tags.Count;
        var globalCount = module.ImportsOfKind[GlobalKind].Count + module.Globals.Count;
        importSection.Unsigned((uint)(imports.Count + 2 + tagCount + globalCount));
        foreach (var function in imports)
        {
            Import(importSection, FunctionName(function), FunctionKind);
            importSection.Unsigned(FunctionType(module, function));
        }
        Import(importSection, "table", TableKind);
        importSection.Byte(FuncReference);
        importSection.Byte(LimitsMinimumOnly);
        importSection.Unsigned((uint)tableSize);
        Import(importSection, "memory", MemoryKind);
        importSection.Write(MemoryType(module, bytes));
        for (var tag = 0; tag < tagCount; tag++)
        {
            Import(importSection, "tag" + tag, TagKind);
            importSection.Byte(0);
            importSection.Unsigned(tag < module.ImportsOfKind[TagKind].Count
                ? module.Imports[module.ImportsOfKind[TagKind][tag]].Type
                : module.Tags[tag - module.ImportsOfKind[TagKind].Count]);
        }
        for (var global = 0; global < globalCount; global++)
        {
            Import(importSection, "global" + global, GlobalKind);
            var range = global < module.ImportsOfKind[GlobalKind].Count
                ? module.Imports[module.ImportsOfKind[GlobalKind][global]].Descriptor
                : module.Globals[global - module.ImportsOfKind[GlobalKind].Count].Type;
            importSection.Write(bytes.AsSpan(range.Start, range.Length));
        }
        output.Section(2, importSection);

        var functionSection = new WasmMergeSink();
        functionSection.Unsigned((uint)functions.Count);
        foreach (var function in functions) functionSection.Unsigned(FunctionType(module, function));
        output.Section(3, functionSection);

        // One active segment fills the piece's slots of the main module's table as the piece is instantiated.
        var elements = new WasmMergeSink();
        elements.Unsigned(1);
        elements.Unsigned(0);
        I32(elements, firstSlot);
        elements.Byte(End);
        elements.Unsigned((uint)functions.Count);
        for (var index = 0; index < functions.Count; index++) elements.Unsigned((uint)(imports.Count + index));
        output.Section(9, elements);

        var code = new WasmMergeSink();
        code.Unsigned((uint)functions.Count);
        var indices = WasmMergeIndices.None with { Functions = map };
        var body = new WasmMergeSink();
        var imported = (uint)module.ImportsOfKind[FunctionKind].Count;
        foreach (var function in functions)
        {
            body.Clear();
            var range = module.Bodies[(int)(function - imported)];
            WasmExpressionRemapper.Body(bytes, range.Start, range.Length, indices, body);
            code.Unsigned((uint)body.Length);
            code.Write(body.Written);
        }
        output.Section(10, code);
        foreach (var function in importedFunctionIndex.Keys) map[function] = -1;
        foreach (var function in local.Keys) map[function] = -1;
        return output.ToArray();
    }

    private static void Import(WasmMergeSink sink, string name, byte kind)
    {
        sink.Name(ImportModule);
        sink.Name(name);
        sink.Byte(kind);
    }

    private static ReadOnlySpan<byte> MemoryType(WasmMergeModule module, byte[] bytes)
    {
        var range = module.ImportsOfKind[MemoryKind].Count == 1
            ? module.Imports[module.ImportsOfKind[MemoryKind][0]].Descriptor
            : module.Memories[0];
        return bytes.AsSpan(range.Start, range.Length);
    }
}
