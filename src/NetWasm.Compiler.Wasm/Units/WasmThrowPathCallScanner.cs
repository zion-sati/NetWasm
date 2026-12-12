// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

// Reads a body's code backward, keeping for each point whether every path on from it throws: an unreachable, throw,
// throw_ref or rethrow does; a return, return_call or the body's last end does not; a branch takes its target's, which
// for a block, an if and a try_table is the point past its end and for a loop its start, which is never taken to throw
// since the loop comes back to it; a conditional branch, an if's arms and br_table's targets throw only if all of them
// do. A try_table's catches are not paths on from a point: a throw they catch has thrown. A body with the legacy
// exception instructions (try, catch, catch_all, delegate), which the compiler does not write, has no such call.
internal sealed class WasmThrowPathCallScanner : IWasmThrowPathCallScanner
{
    private const byte Unreachable = 0x00;
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte Try = 0x06;
    private const byte Catch = 0x07;
    private const byte Throw = 0x08;
    private const byte Rethrow = 0x09;
    private const byte ThrowRef = 0x0A;
    private const byte End = 0x0B;
    private const byte Br = 0x0C;
    private const byte BrIf = 0x0D;
    private const byte BrTable = 0x0E;
    private const byte Return = 0x0F;
    private const byte Call = 0x10;
    private const byte ReturnCall = 0x12;
    private const byte ReturnCallIndirect = 0x13;
    private const byte Delegate = 0x18;
    private const byte CatchAll = 0x19;
    private const byte TryTable = 0x1F;
    private const byte BrOnNull = 0xD5;
    private const byte BrOnNonNull = 0xD6;
    // What closes the body: its last end, which no block, loop, if or try_table opened.
    private const byte Body = 0x00;

    private static readonly IReadOnlySet<uint> None = ImmutableHashSet<uint>.Empty;

    public IReadOnlySet<uint> Callees(ReadOnlySpan<byte> body)
    {
        var instructions = Decode(body);
        if (instructions is null) return None;

        // What each end closes.
        var closes = new byte[instructions.Count];
        var open = new Stack<byte>();
        for (var index = 0; index < instructions.Count; index++)
        {
            var opcode = instructions[index].Opcode;
            if (opcode is Block or Loop or If or TryTable) open.Push(opcode);
            else if (opcode == End) closes[index] = open.Count == 0 ? Body : open.Pop();
        }

        var frames = new List<Frame>();
        var labels = new List<uint>();
        var onThrowPath = new HashSet<uint>();
        var offThrowPath = new HashSet<uint>();
        var throws = false;
        for (var index = instructions.Count - 1; index >= 0; index--)
        {
            var (position, opcode, callee) = instructions[index];
            switch (opcode)
            {
                case End when closes[index] == Body:
                    throws = false;
                    break;
                case End:
                    frames.Add(new(closes[index] != Loop && throws, throws, null));
                    break;
                case Else:
                    frames[^1] = frames[^1] with { ElseThrows = throws };
                    throws = frames[^1].EndThrows;
                    break;
                case If:
                    throws = throws && (frames[^1].ElseThrows ?? frames[^1].EndThrows);
                    frames.RemoveAt(frames.Count - 1);
                    break;
                case Block or Loop or TryTable:
                    frames.RemoveAt(frames.Count - 1);
                    break;
                case Unreachable or Throw or ThrowRef or Rethrow:
                    throws = true;
                    break;
                case Return or ReturnCall or ReturnCallIndirect:
                    throws = false;
                    break;
                case Br or BrIf or BrTable or BrOnNull or BrOnNonNull:
                    {
                        labels.Clear();
                        WasmIndexOperandScanner.BranchLabels(body, position, labels);
                        var targetsThrow = labels.All(label => label < frames.Count && frames[frames.Count - 1 - (int)label].Throws);
                        throws = opcode is Br or BrTable ? targetsThrow : throws && targetsThrow;
                        break;
                    }
                case Call:
                    (throws ? onThrowPath : offThrowPath).Add(callee);
                    break;
            }
        }
        onThrowPath.ExceptWith(offThrowPath);
        return onThrowPath;
    }

    // The body's instructions in order, each with its position, its first byte and, for a call, its callee; null for a
    // body with the legacy exception instructions.
    private static List<(int Position, byte Opcode, uint Callee)>? Decode(ReadOnlySpan<byte> body)
    {
        var instructions = new List<(int Position, byte Opcode, uint Callee)>();
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var position = WasmIndexOperandScanner.CodeStart(body);
        while (position < body.Length)
        {
            var opcode = body[position];
            if (opcode is Try or Catch or CatchAll or Delegate) return null;
            operands.Clear();
            var next = WasmIndexOperandScanner.Next(body, position, operands);
            instructions.Add((position, opcode, opcode == Call ? operands[0].Index : 0));
            position = next;
        }
        return instructions;
    }

    // A construct read from its end: whether a branch to it throws, whether the point past its end does, and for an if
    // whose else has been read, whether its else arm does.
    private readonly record struct Frame(bool Throws, bool EndThrows, bool? ElseThrows);
}
