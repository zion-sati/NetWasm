// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

// A failed check's throw, `if; i32.const tag; call managed.throw; unreachable; end` (i64.const on wasm64): where its if
// starts and its end ends, how many blocks of the body are open around it, which of the body's calls its call is, and
// the exception kind its tag names.
internal readonly record struct ImplicitThrowTail(int Start, int End, int Depth, int Call, ManagedExceptionKind Kind);

// A branch target operand: where its LEB128 starts and ends, its value, and how many blocks of the body are open where
// it is read. A value of at least that count names the function's own block.
internal readonly record struct BranchLabel(int Start, int End, uint Value, int Depth)
{
    public bool NamesFunction => Value >= Depth;
}

// What the fold reads of a function body: its throws outside every try_table, its branch targets, both in body order,
// where its code starts and where its last end is.
internal sealed record ImplicitThrowTailScan(
    ImmutableArray<ImplicitThrowTail> Tails,
    ImmutableArray<BranchLabel> Labels,
    int CodeStart,
    int LastEnd)
{
    public static ImplicitThrowTailScan Empty { get; } = new([], [], 0, 0);
}

// Reads a body the compiler wrote for the throws a failed check makes. A throw inside a try_table stays: a branch out
// of the try_table would leave its catches. A throw at the body's top level, outside every block, loop and if, stays
// too: its check runs once per call, so folding it saves no work in a loop, and wasm-opt turns a br_if at the top
// level of the block around the body into an if around the rest of the body, which the engine then compiles as a
// different function, slower in some loops and faster in others. A body with the legacy exception instructions, which the compiler does not write, has none to fold.
internal static class ImplicitThrowTailScanner
{
    private const byte Unreachable = 0x00;
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte Catch = 0x07;
    private const byte Rethrow = 0x09;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte BranchTable = 0x0E;
    private const byte Call = 0x10;
    private const byte Delegate = 0x18;
    private const byte CatchAll = 0x19;
    private const byte TryTable = 0x1F;
    private const byte I32Constant = 0x41;
    private const byte I64Constant = 0x42;
    private const byte EmptyBlockType = 0x40;
    private const byte RefFunc = 0xD2;
    private const byte BranchOnNull = 0xD5;
    private const byte BranchOnNonNull = 0xD6;

    public static ImplicitThrowTailScan Scan(byte[] body, int throwFunction)
    {
        ArgumentNullException.ThrowIfNull(body);
        var codeStart = WasmIndexOperandScanner.CodeStart(body);
        var tails = ImmutableArray.CreateBuilder<ImplicitThrowTail>();
        var labels = ImmutableArray.CreateBuilder<BranchLabel>();
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        // Whether each open block is a try_table, innermost last.
        var open = new Stack<bool>();
        var regions = 0;
        var calls = 0;
        var position = codeStart;
        while (position < body.Length)
        {
            switch (body[position])
            {
                case If when regions == 0 && open.Count > 0 && Tail(body, position, throwFunction) is { } tail:
                    tails.Add(new(position, tail.End, open.Count, calls++, tail.Kind));
                    position = tail.End;
                    continue;
                case Block or Loop or If:
                    open.Push(false);
                    break;
                case TryTable:
                    // A catch's label names a block around the try_table, not the try_table itself.
                    Catches(body, position, open.Count, labels);
                    open.Push(true);
                    regions++;
                    break;
                case End when open.Count == 0:
                    if (position != body.Length - 1)
                    {
                        throw new InvalidDataException($"A function body has code after its last end, at byte {position}.");
                    }
                    return new(tails.ToImmutable(), labels.ToImmutable(), codeStart, position);
                case End:
                    if (open.Pop()) regions--;
                    break;
                case Branch or BranchIf or BranchOnNull or BranchOnNonNull:
                    {
                        var at = position + 1;
                        labels.Add(Label(body, ref at, open.Count));
                        break;
                    }
                case BranchTable:
                    {
                        var at = position + 1;
                        var count = Unsigned(body, ref at);
                        for (var label = 0u; label <= count; label++) labels.Add(Label(body, ref at, open.Count));
                        break;
                    }
                case Try or Catch or CatchAll or Delegate or Rethrow:
                    return ImplicitThrowTailScan.Empty;
            }
            operands.Clear();
            var next = WasmIndexOperandScanner.Next(body, position, operands);
            foreach (var operand in operands)
            {
                if (operand.Space == WasmIndexSpace.Function && body[operand.Offset - 1] != RefFunc) calls++;
            }
            position = next;
        }
        throw new InvalidDataException("A function body has no last end.");
    }

    // Where the throw a failed check makes at position ends, and its kind; null when the if at position is not one.
    private static (int End, ManagedExceptionKind Kind)? Tail(byte[] body, int position, int throwFunction)
    {
        var at = position + 1;
        if (!At(body, at, EmptyBlockType) || !(At(body, at + 1, I32Constant) || At(body, at + 1, I64Constant)))
        {
            return null;
        }
        at += 2;
        var tag = Signed(body, ref at);
        if (tag < 1 || tag >= RuntimeExceptionGetters.TagLimit || !At(body, at++, Call) ||
            Unsigned(body, ref at) != (uint)throwFunction || !At(body, at, Unreachable) || !At(body, at + 1, End))
        {
            return null;
        }
        return (at + 2, RuntimeExceptionGetters.KindOf((int)tag));
    }

    private static void Catches(byte[] body, int position, int depth, ImmutableArray<BranchLabel>.Builder labels)
    {
        var at = position + 1;
        _ = Signed(body, ref at);
        var count = Unsigned(body, ref at);
        for (var clause = 0u; clause < count; clause++)
        {
            var kind = body[at++];
            if (kind is 0x00 or 0x01) _ = Unsigned(body, ref at);
            labels.Add(Label(body, ref at, depth));
        }
    }

    private static BranchLabel Label(byte[] body, ref int at, int depth)
    {
        var start = at;
        var value = Unsigned(body, ref at);
        return new(start, at, value, depth);
    }

    private static bool At(byte[] body, int position, byte value) => position < body.Length && body[position] == value;

    private static uint Unsigned(byte[] body, ref int at)
    {
        uint value = 0;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var next = body[at++];
            value |= (uint)(next & 0x7F) << shift;
            if ((next & 0x80) == 0) return value;
        }
        throw new InvalidDataException("A u32 LEB128 is longer than five bytes.");
    }

    private static long Signed(byte[] body, ref int at)
    {
        long value = 0;
        var shift = 0;
        byte next;
        do
        {
            if (shift >= 70) throw new InvalidDataException("A LEB128 is longer than ten bytes.");
            next = body[at++];
            value |= (long)(next & 0x7F) << shift;
            shift += 7;
        }
        while ((next & 0x80) != 0);
        if (shift < 64 && (next & 0x40) != 0) value |= -1L << shift;
        return value;
    }
}
