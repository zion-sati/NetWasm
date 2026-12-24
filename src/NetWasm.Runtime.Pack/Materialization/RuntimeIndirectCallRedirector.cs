// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Runtime.Pack.Materialization;

// A managed delegate's native pointer is a number the function table does not hold, so native code that calls one must ask
// first. Each trampoline named here asks; it takes a call's arguments and then the pointer, which is what call_indirect
// takes. So each indirect call with a trampoline's signature becomes a call of that trampoline, except the trampoline's
// own. The linker pads the two indices of a call_indirect to five bytes each, and the call fits in their place: nothing
// moves, and offsets that debug information and hints hold stay right.
internal sealed class RuntimeIndirectCallRedirector : IRuntimeIndirectCallRedirector
{
    private const byte TypeSection = 1, ImportSection = 2, FunctionSection = 3, ExportSection = 7, CodeSection = 10;
    private const byte FunctionType = 0x60, FunctionKind = 0, TableKind = 1;
    private const byte Nop = 0x01, Call = 0x10, CallIndirect = 0x11, ReturnCall = 0x12, ReturnCallIndirect = 0x13;
    private const int IndexBytes = 5;
    private const string FunctionTable = "__indirect_function_table";

    public byte[] Redirect(ReadOnlyMemory<byte> module, ImmutableArray<string> trampolines)
    {
        if (trampolines.IsDefault)
            throw new ArgumentException("The trampolines are required.", nameof(trampolines));
        var patched = module.ToArray();
        if (trampolines.IsEmpty)
            return patched;
        var source = module.Span;
        if (!WasmImportSection.HasHeader(source))
            throw WasmMergeRead.Invalid("it has no core module header");
        var sections = Sections(source);
        var types = Types(source, Required(sections, TypeSection));
        var imported = ImportedFunctionTypes(source, sections);
        var functions = imported.AddRange(DefinedFunctionTypes(source, Required(sections, FunctionSection)));
        var exports = Exports(source, Required(sections, ExportSection));
        if (!exports.TryGetValue((FunctionTable, TableKind), out var table))
            throw WasmMergeRead.Invalid("it does not export its function table");
        // An int and a pointer are one value type on wasm32, so trampolines can share a signature. Each asks the same question,
        // and the first of them serves.
        var targets = new Dictionary<string, uint>(StringComparer.Ordinal);
        var asking = new HashSet<uint>();
        foreach (var trampoline in trampolines)
        {
            if (!exports.TryGetValue((trampoline, FunctionKind), out var function))
                throw WasmMergeRead.Invalid($"it does not export {trampoline}");
            if (function >= functions.Length)
                throw WasmMergeRead.Invalid($"{trampoline} names no function");
            var (parameters, results) = types[(int)functions[(int)function]];
            if (parameters.Length == 0)
                throw WasmMergeRead.Invalid($"{trampoline} takes no function pointer");
            targets.TryAdd(Key(parameters.AsSpan(0, parameters.Length - 1), results), function);
            asking.Add(function);
        }
        var byType = new Dictionary<uint, uint>();
        for (var type = 0; type < types.Count; type++)
        {
            if (targets.TryGetValue(Key(types[type].Parameters, types[type].Results), out var function))
                byType.Add((uint)type, function);
        }
        Patch(module, Required(sections, CodeSection), imported.Length, table, byType, asking, patched);
        return patched;
    }

    private static void Patch(ReadOnlyMemory<byte> module, WasmMergeRange code, int imported, uint table,
        Dictionary<uint, uint> byType, HashSet<uint> trampolines, byte[] patched)
    {
        var at = code.Start;
        var bodies = WasmMergeRead.Unsigned(module.Span, ref at);
        for (var index = 0u; index < bodies; index++)
        {
            var length = checked((int)WasmMergeRead.Unsigned(module.Span, ref at));
            if (!trampolines.Contains((uint)imported + index))
            {
                WasmExpressionRemapper.Walk(module.Span, at, length, (offset, opcode) =>
                {
                    if (opcode is CallIndirect or ReturnCallIndirect)
                        PatchCall(module.Span, offset, opcode, table, byType, patched);
                });
            }
            at += length;
        }
    }

    private static void PatchCall(ReadOnlySpan<byte> module, int offset, byte opcode, uint table,
        Dictionary<uint, uint> byType, byte[] patched)
    {
        var at = offset + 1;
        var type = WasmMergeRead.Unsigned(module, ref at);
        if (WasmMergeRead.Unsigned(module, ref at) != table || !byType.TryGetValue(type, out var function))
            return;
        if (at - offset < 1 + IndexBytes)
            throw WasmMergeRead.Invalid("the linker did not pad an indirect call's indices");
        patched[offset] = opcode == CallIndirect ? Call : ReturnCall;
        for (var index = 0; index < IndexBytes; index++)
        {
            patched[offset + 1 + index] = (byte)(function & 0x7f | (index == IndexBytes - 1 ? 0u : 0x80u));
            function >>= 7;
        }
        patched.AsSpan(offset + 1 + IndexBytes, at - offset - 1 - IndexBytes).Fill(Nop);
    }

    private static Dictionary<byte, WasmMergeRange> Sections(ReadOnlySpan<byte> module)
    {
        var sections = new Dictionary<byte, WasmMergeRange>();
        for (var at = WasmImportSection.HeaderLength; at < module.Length;)
        {
            var id = WasmMergeRead.Byte(module, ref at);
            var length = WasmMergeRead.Unsigned(module, ref at);
            var start = at;
            WasmMergeRead.Bytes(module, ref at, length);
            if (id != 0 && !sections.TryAdd(id, new(start, (int)length)))
                throw WasmMergeRead.Invalid($"it has section {id} twice");
        }
        return sections;
    }

    private static WasmMergeRange Required(Dictionary<byte, WasmMergeRange> sections, byte id) =>
        sections.TryGetValue(id, out var section) ? section : throw WasmMergeRead.Invalid($"it has no section {id}");

    private static List<(byte[] Parameters, byte[] Results)> Types(ReadOnlySpan<byte> module, WasmMergeRange section)
    {
        var at = section.Start;
        var types = new List<(byte[], byte[])>();
        for (var count = WasmMergeRead.Unsigned(module, ref at); count > 0; count--)
        {
            if (WasmMergeRead.Byte(module, ref at) != FunctionType)
                throw WasmMergeRead.Invalid("it holds a type that is no function type");
            types.Add((ValueTypes(module, ref at), ValueTypes(module, ref at)));
        }
        return types;
    }

    // Value types as they are encoded. C code has only one-byte ones, and only those match a trampoline.
    private static byte[] ValueTypes(ReadOnlySpan<byte> module, ref int at)
    {
        var count = WasmMergeRead.Unsigned(module, ref at);
        var start = at;
        for (; count > 0; count--)
            WasmMergeRead.ValueType(module, ref at);
        return module[start..at].ToArray();
    }

    private static string Key(ReadOnlySpan<byte> parameters, ReadOnlySpan<byte> results) =>
        Convert.ToHexString(parameters) + ">" + Convert.ToHexString(results);

    // Function indices count the imported functions first, then the module's own.
    private static ImmutableArray<uint> ImportedFunctionTypes(ReadOnlySpan<byte> module, Dictionary<byte, WasmMergeRange> sections)
    {
        if (!sections.TryGetValue(ImportSection, out var imports))
            return [];
        var types = ImmutableArray.CreateBuilder<uint>();
        var section = module.Slice(imports.Start, imports.Length);
        var offset = 0;
        for (var count = WasmImportSection.ReadUnsigned(section, ref offset); count > 0; count--)
        {
            WasmImportSection.ReadName(section, ref offset);
            WasmImportSection.ReadName(section, ref offset);
            var kind = WasmMergeRead.Byte(section, ref offset);
            var description = offset;
            offset = WasmImportSection.SkipDescription(section, offset, kind);
            if (kind == FunctionKind)
                types.Add(WasmMergeRead.Unsigned(section, ref description));
        }
        return types.ToImmutable();
    }

    private static ImmutableArray<uint> DefinedFunctionTypes(ReadOnlySpan<byte> module, WasmMergeRange section)
    {
        var at = section.Start;
        var types = ImmutableArray.CreateBuilder<uint>();
        for (var count = WasmMergeRead.Unsigned(module, ref at); count > 0; count--)
            types.Add(WasmMergeRead.Unsigned(module, ref at));
        return types.ToImmutable();
    }

    private static Dictionary<(string Name, byte Kind), uint> Exports(ReadOnlySpan<byte> module, WasmMergeRange section)
    {
        var at = section.Start;
        var exports = new Dictionary<(string, byte), uint>();
        for (var count = WasmMergeRead.Unsigned(module, ref at); count > 0; count--)
        {
            var name = WasmMergeRead.Name(module, ref at);
            var kind = WasmMergeRead.Byte(module, ref at);
            exports[(name, kind)] = WasmMergeRead.Unsigned(module, ref at);
        }
        return exports;
    }
}
