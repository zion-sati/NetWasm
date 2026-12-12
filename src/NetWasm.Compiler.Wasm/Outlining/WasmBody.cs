// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Outlining;

// One instruction of a decoded body: where its bytes are, its opcode, how many constructs are open around it, the
// instruction it pairs with, the innermost construct around it, and the index it names. An opener, its else (or a
// legacy try's catches) and its end share the depth outside the construct. Match is an opener's end, an else's or
// catch's end, and an end's opener; -1 for any other instruction and for the body's last end. Enclosing is the opener
// of the innermost construct open around the instruction (around an opener, else or end: around its construct); -1 at
// the body's top level. Index is a call's or return_call's function and a local.get's, local.set's or local.tee's
// local; 0 for any other instruction.
internal readonly record struct WasmBodyInstruction(
    int Offset, int Length, byte Opcode, int Depth, int Match, int Enclosing, uint Index = 0);

/// <summary>
/// A function body decoded instruction by instruction, for a pass that moves some of its code into a function of its
/// own: its locals' types, parameters first, its results, the call of the program as read each of its calls makes, and
/// each instruction with the constructs open around it. Its bytes are read as they are; the rest is decoded when first
/// read, so that a test on the bytes alone can pass a body over undecoded. It reads what WasmIndexOperandScanner reads
/// and rejects the rest, when it decodes.
/// </summary>
internal sealed class WasmBody
{
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte Try = 0x06;
    private const byte Catch = 0x07;
    private const byte End = 0x0B;
    private const byte Delegate = 0x18;
    private const byte CatchAll = 0x19;
    private const byte TryTable = 0x1F;
    private const byte Call = 0x10;
    private const byte ReturnCall = 0x12;
    private const byte LocalGet = 0x20;
    private const byte LocalTee = 0x22;

    private readonly WasmFunctionDefinition _function;
    private readonly WasmTargetLayout _target;
    private Decoded? _decoded;

    public WasmBody(WasmFunctionDefinition function, WasmTargetLayout target)
    {
        _function = function ?? throw new ArgumentNullException(nameof(function));
        _target = target ?? throw new ArgumentNullException(nameof(target));
    }

    public byte[] Bytes => _function.Body;

    // Where the code starts, past the local declarations.
    public int CodeStart => Contents.CodeStart;

    // Every local's type: the parameters', then the declared locals'.
    public ImmutableArray<WasmValueType> Locals => Contents.Locals;

    public int ParameterCount => _function.Type.Parameters.Length;

    public ImmutableArray<WasmValueType> Results => Contents.Results;

    // Every instruction, the body's last end included.
    public ImmutableArray<WasmBodyInstruction> Instructions => Contents.Instructions;

    // The function's call sites (WasmFunctionDefinition.CallSites): one a call, in body order, or none.
    public ImmutableArray<long> CallSites => _function.CallSites;

    // How many calls (call and return_call) the instructions before each one make, and past the last, all of them.
    public ImmutableArray<int> CallsBefore => Contents.CallsBefore;

    private Decoded Contents => _decoded ??= Decode(_function, _target);

    private static Decoded Decode(WasmFunctionDefinition function, WasmTargetLayout target)
    {
        var bytes = function.Body;
        var locals = ImmutableArray.CreateBuilder<WasmValueType>();
        foreach (var parameter in function.Type.Parameters) locals.Add(WasmValueTypes.FromCli(parameter, target));
        var position = 0;
        var groups = Unsigned(bytes, ref position);
        for (var group = 0u; group < groups; group++)
        {
            var count = Unsigned(bytes, ref position);
            if (position >= bytes.Length) throw new InvalidDataException("The function body ends inside its locals.");
            var type = (WasmValueType)bytes[position++];
            for (var local = 0u; local < count; local++) locals.Add(type);
        }
        var codeStart = WasmIndexOperandScanner.CodeStart(bytes);
        var results = function.Type.Results.Select(result => WasmValueTypes.FromCli(result, target)).ToImmutableArray();
        var instructions = Decode(bytes, codeStart);
        var callsBefore = new int[instructions.Length + 1];
        for (var instruction = 0; instruction < instructions.Length; instruction++)
        {
            callsBefore[instruction + 1] = callsBefore[instruction] +
                (instructions[instruction].Opcode is Call or ReturnCall ? 1 : 0);
        }
        var callSites = function.CallSites;
        if (!callSites.IsEmpty && callSites.Length != callsBefore[^1])
        {
            throw new InvalidDataException(
                $"The function body makes {callsBefore[^1]} calls but names the sites of {callSites.Length}.");
        }
        return new(codeStart, locals.ToImmutable(), results, instructions, ImmutableArray.Create(callsBefore));
    }

    private static ImmutableArray<WasmBodyInstruction> Decode(byte[] bytes, int codeStart)
    {
        var instructions = new List<WasmBodyInstruction>();
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        // The open constructs' openers, and the else and catches each has met.
        var open = new Stack<(int Opener, List<int>? Middles)>();
        var position = codeStart;
        var ended = false;
        while (position < bytes.Length)
        {
            if (ended) throw new InvalidDataException($"The function body goes on past its last end, at byte {position}.");
            var next = WasmIndexOperandScanner.Next(bytes, position, operands);
            operands.Clear();
            var opcode = bytes[position];
            var index = instructions.Count;
            var enclosing = open.Count == 0 ? -1 : open.Peek().Opener;
            switch (opcode)
            {
                case Block or Loop or If or Try or TryTable:
                    instructions.Add(new(position, next - position, opcode, open.Count, -1, enclosing));
                    open.Push((index, null));
                    break;
                case Else or Catch or CatchAll:
                    {
                        if (open.Count == 0) throw Unmatched(opcode, position);
                        var (opener, middles) = open.Pop();
                        var expected = opcode == Else ? If : Try;
                        if (instructions[opener].Opcode != expected) throw Unmatched(opcode, position);
                        (middles ??= []).Add(index);
                        open.Push((opener, middles));
                        instructions.Add(new(position, next - position, opcode, open.Count - 1, -1,
                            instructions[opener].Enclosing));
                        break;
                    }
                case End or Delegate:
                    {
                        if (open.Count == 0)
                        {
                            if (opcode == Delegate) throw Unmatched(opcode, position);
                            instructions.Add(new(position, next - position, opcode, 0, -1, -1));
                            ended = true;
                            break;
                        }
                        var (opener, middles) = open.Pop();
                        if (opcode == Delegate && instructions[opener].Opcode != Try) throw Unmatched(opcode, position);
                        instructions[opener] = instructions[opener] with { Match = index };
                        foreach (var middle in middles ?? []) instructions[middle] = instructions[middle] with { Match = index };
                        instructions.Add(new(position, next - position, opcode, open.Count, opener,
                            instructions[opener].Enclosing));
                        break;
                    }
                case Call or ReturnCall or >= LocalGet and <= LocalTee:
                    {
                        var immediate = position + 1;
                        instructions.Add(new(position, next - position, opcode, open.Count, -1, enclosing,
                            Unsigned(bytes, ref immediate)));
                        break;
                    }
                default:
                    instructions.Add(new(position, next - position, opcode, open.Count, -1, enclosing));
                    break;
            }
            position = next;
        }
        if (!ended) throw new InvalidDataException("The function body ends before its last end.");
        return [.. instructions];
    }

    private static InvalidDataException Unmatched(byte opcode, int position) =>
        new($"The instruction 0x{opcode:x2} at byte {position} closes no construct it belongs to.");

    private static uint Unsigned(byte[] bytes, ref int position)
    {
        uint value = 0;
        for (var shift = 0; shift < 35; shift += 7)
        {
            if (position >= bytes.Length) throw new InvalidDataException("The function body ends inside a LEB128 number.");
            var current = bytes[position++];
            value |= (uint)(current & 0x7F) << shift;
            if ((current & 0x80) == 0) return value;
        }
        throw new InvalidDataException($"A LEB128 number at byte {position} is longer than a u32's five bytes.");
    }

    private sealed record Decoded(
        int CodeStart,
        ImmutableArray<WasmValueType> Locals,
        ImmutableArray<WasmValueType> Results,
        ImmutableArray<WasmBodyInstruction> Instructions,
        ImmutableArray<int> CallsBefore);
}
