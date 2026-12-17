// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System;

namespace NetWasm.Compiler.ComponentModel.Merging;

// Where one input's indices land in the merged module, by index space; without maps, as an
// input is read, indices are only read past.
internal sealed record WasmMergeIndices(
    int[]? Types, int[]? Functions, int[]? Tables, int[]? Memories, int[]? Globals, int[]? Tags, int[]? Data,
    int[]? Elements)
{
    public static WasmMergeIndices None { get; } = new(null, null, null, null, null, null, null, null);
}

internal enum WasmIndexSpace : byte { Type, Function, Table, Memory, Global, Tag, Data, Element }

// Told of each index a function body names, by index space, as it is read (WasmExpressionRemapper.Observe); the code
// splitter learns from it what a function it moves refers to.
internal interface IWasmIndexObserver
{
    // A function index names a call's target (call, return_call) or takes a reference (ref.func: reference is true).
    void Function(uint index, bool reference);

    void Index(WasmIndexSpace space, uint index);
}

/// <summary>
/// Copies a function body or constant expression of one input into the merged module, rewriting
/// only the immediates that name an index which moved; every other byte is copied as it is.
/// Without indices it only finds where the expression ends.
/// </summary>
internal static class WasmExpressionRemapper
{
    private enum Immediate : byte
    {
        Unsupported, None, End, Skip, Block, BrTable, Function, CallIndirect, Type, Global, Table, MemArg, Memory, F32,
        F64, RefNull, SelectTyped, Tag, TryTable, Misc, Vector, Atomic,
    }

    private enum MiscImmediate : byte
    {
        Unsupported, None, MemoryInit, DataDrop, MemoryCopy, MemoryFill, TableInit, ElementDrop, TableCopy, Table,
    }

    private enum VectorImmediate : byte { None, MemArg, Bytes16, Lane, MemArgLane }

    private enum AtomicImmediate : byte { Unsupported, MemArg, Fence }

    private static readonly Immediate[] Opcodes = OpcodeImmediates();
    private static readonly MiscImmediate[] MiscOpcodes = MiscImmediates();
    private static readonly VectorImmediate[] VectorOpcodes = VectorImmediates();
    private static readonly AtomicImmediate[] AtomicOpcodes = AtomicImmediates();

    // A function body: its locals, then its instructions to the end of the body.
    public static void Body(ReadOnlySpan<byte> code, int start, int length, WasmMergeIndices indices, WasmMergeSink? sink) =>
        Instructions(code, start, Locals(code, start, indices), start + length, false, indices, sink);

    // Each instruction of a function body, by its offset and its opcode (a prefixed instruction by its prefix), as the
    // debug line writer reads a linked module; nothing is copied.
    public static void Walk(ReadOnlySpan<byte> code, int start, int length, Action<int, byte> visit)
    {
        ArgumentNullException.ThrowIfNull(visit);
        Instructions(code, start, Locals(code, start, WasmMergeIndices.None), start + length, false, WasmMergeIndices.None,
            null, visit);
    }

    private static int Locals(ReadOnlySpan<byte> code, int at, WasmMergeIndices indices)
    {
        for (var groups = WasmMergeRead.Unsigned(code, ref at); groups > 0; groups--)
        {
            WasmMergeRead.Skip(code, ref at);
            ValueType(code, ref at, indices);
        }
        return at;
    }

    // A value type in a body: a typed reference's heap type names a type index, so a copy that renumbers types
    // refuses it, where a read in place takes it.
    private static void ValueType(ReadOnlySpan<byte> code, ref int at, WasmMergeIndices indices)
    {
        if (WasmMergeRead.ValueType(code, ref at) && indices.Types is not null) throw WasmMergeRead.TypedReferences();
    }

    // Each index a function body names, told to the observer by index space as it is read; nothing is copied.
    public static void Observe(ReadOnlySpan<byte> code, int start, int length, IWasmIndexObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        Instructions(code, start, Locals(code, start, WasmMergeIndices.None), start + length, false, WasmMergeIndices.None,
            null, null, observer);
    }

    // A constant expression, through its end; returns where it ends.
    public static int Constant(ReadOnlySpan<byte> code, int at, WasmMergeIndices indices, WasmMergeSink? sink) =>
        Instructions(code, at, at, code.Length, true, indices, sink);

    private static int Instructions(ReadOnlySpan<byte> code, int copied, int at, int limit, bool constant,
        WasmMergeIndices indices, WasmMergeSink? sink, Action<int, byte>? visit = null, IWasmIndexObserver? observer = null)
    {
        while (at < limit)
        {
            var offset = at;
            var opcode = WasmMergeRead.Byte(code, ref at);
            visit?.Invoke(offset, opcode);
            switch (Opcodes[opcode])
            {
                case Immediate.None:
                    break;
                case Immediate.End:
                    if (constant)
                    {
                        sink?.Write(code[copied..at]);
                        return at;
                    }
                    break;
                case Immediate.Skip:
                    WasmMergeRead.Skip(code, ref at);
                    break;
                case Immediate.Block:
                    TypeReference(code, ref at, ref copied, indices, sink);
                    break;
                case Immediate.BrTable:
                    for (var labels = WasmMergeRead.Unsigned(code, ref at); labels > 0; labels--)
                        WasmMergeRead.Skip(code, ref at);
                    WasmMergeRead.Skip(code, ref at);
                    break;
                case Immediate.Function:
                    observer?.Function(Peek(code, at), opcode == 0xd2);
                    Index(code, ref at, ref copied, indices.Functions, sink);
                    break;
                case Immediate.CallIndirect:
                    Observed(code, ref at, ref copied, indices.Types, sink, observer, WasmIndexSpace.Type);
                    Observed(code, ref at, ref copied, indices.Tables, sink, observer, WasmIndexSpace.Table);
                    break;
                case Immediate.Type:
                    Observed(code, ref at, ref copied, indices.Types, sink, observer, WasmIndexSpace.Type);
                    break;
                case Immediate.Global:
                    Observed(code, ref at, ref copied, indices.Globals, sink, observer, WasmIndexSpace.Global);
                    break;
                case Immediate.Table:
                    Observed(code, ref at, ref copied, indices.Tables, sink, observer, WasmIndexSpace.Table);
                    break;
                case Immediate.MemArg:
                    MemArg(code, ref at, ref copied, indices, sink, observer);
                    break;
                case Immediate.Memory:
                    Observed(code, ref at, ref copied, indices.Memories, sink, observer, WasmIndexSpace.Memory);
                    break;
                case Immediate.F32:
                    WasmMergeRead.Bytes(code, ref at, 4);
                    break;
                case Immediate.F64:
                    WasmMergeRead.Bytes(code, ref at, 8);
                    break;
                case Immediate.RefNull:
                    TypeReference(code, ref at, ref copied, indices, sink);
                    break;
                case Immediate.SelectTyped:
                    for (var types = WasmMergeRead.Unsigned(code, ref at); types > 0; types--)
                        ValueType(code, ref at, indices);
                    break;
                case Immediate.Tag:
                    Observed(code, ref at, ref copied, indices.Tags, sink, observer, WasmIndexSpace.Tag);
                    break;
                case Immediate.TryTable:
                    TypeReference(code, ref at, ref copied, indices, sink);
                    for (var catches = WasmMergeRead.Unsigned(code, ref at); catches > 0; catches--)
                    {
                        var kind = WasmMergeRead.Byte(code, ref at);
                        if (kind > 3) throw WasmMergeRead.Invalid($"a core module holds a try_table catch of kind {kind}");
                        if (kind < 2) Observed(code, ref at, ref copied, indices.Tags, sink, observer, WasmIndexSpace.Tag);
                        WasmMergeRead.Skip(code, ref at);
                    }
                    break;
                case Immediate.Misc:
                    Misc(code, ref at, ref copied, indices, sink, observer);
                    break;
                case Immediate.Vector:
                    Vector(code, ref at, ref copied, indices, sink, observer);
                    break;
                case Immediate.Atomic:
                    Atomic(code, ref at, ref copied, indices, sink, observer);
                    break;
                default:
                    throw Unsupported($"0x{opcode:x2}");
            }
        }
        if (constant || at != limit)
            throw WasmMergeRead.Invalid("a core module holds an expression that runs past its end");
        sink?.Write(code[copied..at]);
        return at;
    }

    private static void Misc(ReadOnlySpan<byte> code, ref int at, ref int copied, WasmMergeIndices indices,
        WasmMergeSink? sink, IWasmIndexObserver? observer)
    {
        var instruction = WasmMergeRead.Unsigned(code, ref at);
        switch (instruction < MiscOpcodes.Length ? MiscOpcodes[instruction] : MiscImmediate.Unsupported)
        {
            case MiscImmediate.None:
                break;
            case MiscImmediate.MemoryInit:
                Observed(code, ref at, ref copied, indices.Data, sink, observer, WasmIndexSpace.Data);
                Observed(code, ref at, ref copied, indices.Memories, sink, observer, WasmIndexSpace.Memory);
                break;
            case MiscImmediate.DataDrop:
                Observed(code, ref at, ref copied, indices.Data, sink, observer, WasmIndexSpace.Data);
                break;
            case MiscImmediate.MemoryCopy:
                Observed(code, ref at, ref copied, indices.Memories, sink, observer, WasmIndexSpace.Memory);
                Observed(code, ref at, ref copied, indices.Memories, sink, observer, WasmIndexSpace.Memory);
                break;
            case MiscImmediate.MemoryFill:
                Observed(code, ref at, ref copied, indices.Memories, sink, observer, WasmIndexSpace.Memory);
                break;
            case MiscImmediate.TableInit:
                Observed(code, ref at, ref copied, indices.Elements, sink, observer, WasmIndexSpace.Element);
                Observed(code, ref at, ref copied, indices.Tables, sink, observer, WasmIndexSpace.Table);
                break;
            case MiscImmediate.ElementDrop:
                Observed(code, ref at, ref copied, indices.Elements, sink, observer, WasmIndexSpace.Element);
                break;
            case MiscImmediate.TableCopy:
                Observed(code, ref at, ref copied, indices.Tables, sink, observer, WasmIndexSpace.Table);
                Observed(code, ref at, ref copied, indices.Tables, sink, observer, WasmIndexSpace.Table);
                break;
            case MiscImmediate.Table:
                Observed(code, ref at, ref copied, indices.Tables, sink, observer, WasmIndexSpace.Table);
                break;
            default:
                throw Unsupported($"0xfc {instruction}");
        }
    }

    private static void Vector(ReadOnlySpan<byte> code, ref int at, ref int copied, WasmMergeIndices indices,
        WasmMergeSink? sink, IWasmIndexObserver? observer)
    {
        var instruction = WasmMergeRead.Unsigned(code, ref at);
        if (instruction >= VectorOpcodes.Length) throw Unsupported($"0xfd {instruction}");
        switch (VectorOpcodes[instruction])
        {
            case VectorImmediate.MemArg:
                MemArg(code, ref at, ref copied, indices, sink, observer);
                break;
            case VectorImmediate.Bytes16:
                WasmMergeRead.Bytes(code, ref at, 16);
                break;
            case VectorImmediate.Lane:
                WasmMergeRead.Byte(code, ref at);
                break;
            case VectorImmediate.MemArgLane:
                MemArg(code, ref at, ref copied, indices, sink, observer);
                WasmMergeRead.Byte(code, ref at);
                break;
        }
    }

    private static void Atomic(ReadOnlySpan<byte> code, ref int at, ref int copied, WasmMergeIndices indices,
        WasmMergeSink? sink, IWasmIndexObserver? observer)
    {
        var instruction = WasmMergeRead.Unsigned(code, ref at);
        switch (instruction < AtomicOpcodes.Length ? AtomicOpcodes[instruction] : AtomicImmediate.Unsupported)
        {
            case AtomicImmediate.MemArg:
                MemArg(code, ref at, ref copied, indices, sink, observer);
                break;
            case AtomicImmediate.Fence:
                WasmMergeRead.Byte(code, ref at);
                break;
            default:
                throw Unsupported($"0xfe {instruction}");
        }
    }

    // A memory access: its alignment, which carries an explicit memory index when bit 6 is set,
    // and its offset. An access of memory 0 that lands elsewhere gains an explicit index.
    private static void MemArg(ReadOnlySpan<byte> code, ref int at, ref int copied, WasmMergeIndices indices,
        WasmMergeSink? sink, IWasmIndexObserver? observer)
    {
        var start = at;
        var alignment = WasmMergeRead.Unsigned(code, ref at);
        if ((alignment & 0x40) != 0)
        {
            Observed(code, ref at, ref copied, indices.Memories, sink, observer, WasmIndexSpace.Memory);
        }
        else if (indices.Memories is { } memories && Mapped(memories, 0) is var memory and not 0)
        {
            sink!.Write(code[copied..start]);
            sink.Unsigned(alignment | 0x40);
            sink.Unsigned((uint)memory);
            copied = at;
        }
        WasmMergeRead.Skip(code, ref at);
    }

    // A block type or heap type: an empty block or a value or abstract heap type in one byte, or
    // a type index as a non-negative signed LEB128.
    private static void TypeReference(ReadOnlySpan<byte> code, ref int at, ref int copied, WasmMergeIndices indices,
        WasmMergeSink? sink)
    {
        var first = WasmMergeRead.Byte(code, ref at);
        if (first is 0x63 or 0x64)
        {
            // A block type that is a typed reference: its heap type names a type index.
            if (indices.Types is not null) throw WasmMergeRead.TypedReferences();
            WasmMergeRead.Skip(code, ref at);
            return;
        }
        if (first is >= 0x40 and <= 0x7f) return;
        at--;
        Index(code, ref at, ref copied, indices.Types, sink, signed: true);
    }

    private static void Observed(ReadOnlySpan<byte> code, ref int at, ref int copied, int[]? map, WasmMergeSink? sink,
        IWasmIndexObserver? observer, WasmIndexSpace space, bool signed = false)
    {
        observer?.Index(space, Peek(code, at));
        Index(code, ref at, ref copied, map, sink, signed);
    }

    private static uint Peek(ReadOnlySpan<byte> code, int at) => WasmMergeRead.Unsigned(code, ref at);

    private static void Index(ReadOnlySpan<byte> code, ref int at, ref int copied, int[]? map, WasmMergeSink? sink,
        bool signed = false)
    {
        var start = at;
        var value = WasmMergeRead.Unsigned(code, ref at);
        if (map is null) return;
        var mapped = (uint)Mapped(map, value);
        if (mapped == value) return;
        sink!.Write(code[copied..start]);
        if (signed) sink.Signed(mapped);
        else sink.Unsigned(mapped);
        copied = at;
    }

    public static int Mapped(int[] map, uint index) =>
        index < map.Length ? map[index] : throw WasmMergeRead.Invalid($"a core module refers to index {index}, which it does not define");

    private static Core.CompilerException Unsupported(string instruction) =>
        WasmMergeRead.Invalid($"a core module uses instruction {instruction}, which the merger does not copy");

    private static Immediate[] OpcodeImmediates()
    {
        var kinds = new Immediate[256];
        void Set(int from, int to, Immediate kind) => Array.Fill(kinds, kind, from, to - from + 1);
        Set(0x00, 0x01, Immediate.None);
        Set(0x02, 0x04, Immediate.Block);
        Set(0x05, 0x05, Immediate.None);
        Set(0x06, 0x06, Immediate.Block);
        Set(0x07, 0x08, Immediate.Tag);
        Set(0x09, 0x09, Immediate.Skip);
        Set(0x0a, 0x0a, Immediate.None);
        Set(0x0b, 0x0b, Immediate.End);
        Set(0x0c, 0x0d, Immediate.Skip);
        Set(0x0e, 0x0e, Immediate.BrTable);
        Set(0x0f, 0x0f, Immediate.None);
        Set(0x10, 0x10, Immediate.Function);
        Set(0x11, 0x11, Immediate.CallIndirect);
        Set(0x12, 0x12, Immediate.Function);
        Set(0x13, 0x13, Immediate.CallIndirect);
        Set(0x14, 0x15, Immediate.Type);
        Set(0x18, 0x18, Immediate.Skip);
        Set(0x19, 0x1b, Immediate.None);
        Set(0x1c, 0x1c, Immediate.SelectTyped);
        Set(0x1f, 0x1f, Immediate.TryTable);
        Set(0x20, 0x22, Immediate.Skip);
        Set(0x23, 0x24, Immediate.Global);
        Set(0x25, 0x26, Immediate.Table);
        Set(0x28, 0x3e, Immediate.MemArg);
        Set(0x3f, 0x40, Immediate.Memory);
        Set(0x41, 0x42, Immediate.Skip);
        Set(0x43, 0x43, Immediate.F32);
        Set(0x44, 0x44, Immediate.F64);
        Set(0x45, 0xc4, Immediate.None);
        Set(0xd0, 0xd0, Immediate.RefNull);
        Set(0xd1, 0xd1, Immediate.None);
        Set(0xd2, 0xd2, Immediate.Function);
        Set(0xd3, 0xd4, Immediate.None);
        Set(0xd5, 0xd6, Immediate.Skip);
        Set(0xfc, 0xfc, Immediate.Misc);
        Set(0xfd, 0xfd, Immediate.Vector);
        Set(0xfe, 0xfe, Immediate.Atomic);
        return kinds;
    }

    private static MiscImmediate[] MiscImmediates() =>
    [
        .. Enumerable.Repeat(MiscImmediate.None, 8), MiscImmediate.MemoryInit, MiscImmediate.DataDrop,
        MiscImmediate.MemoryCopy, MiscImmediate.MemoryFill, MiscImmediate.TableInit, MiscImmediate.ElementDrop,
        MiscImmediate.TableCopy, MiscImmediate.Table, MiscImmediate.Table, MiscImmediate.Table,
    ];

    // The SIMD instructions through relaxed SIMD: loads and stores take a memory access, lane
    // loads and stores a lane after it, v128.const and i8x16.shuffle 16 bytes, lane
    // instructions a lane, and the rest nothing.
    private static VectorImmediate[] VectorImmediates()
    {
        var kinds = new VectorImmediate[0x114];
        Array.Fill(kinds, VectorImmediate.MemArg, 0, 12);
        Array.Fill(kinds, VectorImmediate.Bytes16, 12, 2);
        Array.Fill(kinds, VectorImmediate.Lane, 21, 14);
        Array.Fill(kinds, VectorImmediate.MemArgLane, 84, 8);
        Array.Fill(kinds, VectorImmediate.MemArg, 92, 2);
        return kinds;
    }

    private static AtomicImmediate[] AtomicImmediates()
    {
        var kinds = new AtomicImmediate[0x4f];
        Array.Fill(kinds, AtomicImmediate.MemArg, 0, 3);
        kinds[3] = AtomicImmediate.Fence;
        Array.Fill(kinds, AtomicImmediate.MemArg, 0x10, 0x3f);
        return kinds;
    }
}
