// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Numbers the values that the code leading into one loop and the loop itself compute (<see cref="WasmStraightLineValues"/>),
/// instruction by instruction, and keeps how to compute, in front of the loop, each one that the loop never changes.
/// </summary>
/// <remarks>
/// A local the loop does not write has one number in all of it. A value the loop never changes is a constant, such a
/// local, or a sum, difference, product, bitwise operation, shift, wrap or extension of such values: none of them can
/// trap, so computing one early shows nothing. An integer division can, and a load reads memory the loop may write.
/// </remarks>
internal sealed class WasmLoopAddresses(byte[] coreModule, IReadOnlySet<uint> writtenLocals)
{
    // The operands of an address computed once more; a longer one costs the loop's entry more than it saves.
    private const int MaximumOperations = 16;
    private const byte If = 0x04;
    private const byte Else = 0x05;
    private const byte End = 0x0B;
    private const byte BranchIf = 0x0D;
    private const byte Nop = 0x01;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte I32Const = 0x41;
    private const byte I64Const = 0x42;

    private readonly WasmStraightLineValues _values = new();
    private readonly List<int> _stack = [];
    // The numbers of the locals the loop leaves alone, and of all locals the code in front of it named.
    private readonly Dictionary<uint, int> _kept = [];
    private readonly Dictionary<int, Computation> _computations = [];
    private bool _inLoop;

    // The value on the stack at the depth, 1 for the topmost.
    public int Operand(int depth) => _stack.Count >= depth ? _stack[^depth] : _values.Unknown();

    // The number's value as a value plus a constant.
    public (int Root, long Constant) SumOf(int number) => _values.SumOf(number);

    // The number's value as an address, when it is a constant.
    public ulong? AddressOf(int number) => _values.AddressOf(number);

    // From here on the instructions are the loop's.
    public void EnterLoop()
    {
        _inLoop = true;
        _stack.Clear();
        _values.Join();
    }

    public void Read(WasmBodyInstruction instruction)
    {
        var opcode = instruction.Opcode;
        if (!WasmStraightLineEffects.TryGet(opcode, out var pops, out var pushes))
        {
            if (opcode is BranchIf or If && _stack.Count > 0) _stack.RemoveAt(_stack.Count - 1);
            // An if's operands beneath its condition stay on the stack in both arms, but a value a branch, a prefixed
            // instruction or a block's end leaves is not followed.
            if (opcode is not (BranchIf or Nop)) _stack.Clear();
            if (opcode is Else or End) _values.Join();
            return;
        }
        var number = Number(instruction, pops);
        if (opcode is LocalSet or LocalTee) Set(Local(instruction), number);
        _stack.RemoveRange(_stack.Count - int.Min(pops, _stack.Count), int.Min(pops, _stack.Count));
        if (pushes > 0) _stack.Add(number);
    }

    // Writes the code that computes the number's value before the loop; false when the loop may change it, or the code is
    // longer than the loop can win back.
    public bool TryWrite(int number, WasmMergeSink code)
    {
        var pending = new Stack<(int Number, bool Operands)>([(number, true)]);
        var operations = 0;
        while (pending.TryPop(out var next))
        {
            // Each number that waits writes an operation at least.
            if (operations + pending.Count >= MaximumOperations) return false;
            if (!_computations.TryGetValue(next.Number, out var computation)) return false;
            if (next.Operands && computation.First >= 0)
            {
                pending.Push((next.Number, false));
                if (computation.Second >= 0) pending.Push((computation.Second, true));
                pending.Push((computation.First, true));
                continue;
            }
            operations++;
            code.Write(coreModule.AsSpan(computation.Instruction.Offset, computation.Instruction.Next - computation.Instruction.Offset));
        }
        return true;
    }

    private int Number(WasmBodyInstruction instruction, int pops)
    {
        var opcode = instruction.Opcode;
        switch (opcode)
        {
            case LocalGet:
                var local = Local(instruction);
                var held = Get(local);
                if (_inLoop && !writtenLocals.Contains(local)) _computations.TryAdd(held, new(instruction, -1, -1));
                return held;
            case LocalSet or LocalTee:
                return Operand(1);
            case I32Const or I64Const:
                var constant = Constant(instruction);
                var fixedValue = opcode == I32Const ? _values.Constant((int)constant) : _values.Constant(constant);
                if (_inLoop) _computations.TryAdd(fixedValue, new(instruction, -1, -1));
                return fixedValue;
        }
        if (pops is not (1 or 2)) return _values.Unknown();
        var (first, second) = pops == 1 ? (Operand(1), -1) : (Operand(2), Operand(1));
        var number = pops == 1 ? _values.Unary(opcode, first) : _values.Binary(opcode, first, second);
        if (_inLoop && WasmAddressOperations.Contains(opcode) && _computations.ContainsKey(first) &&
            (second < 0 || _computations.ContainsKey(second)))
        {
            _computations.TryAdd(number, new(instruction, first, second));
        }
        return number;
    }

    private int Get(uint local)
    {
        if (_kept.TryGetValue(local, out var kept) && !(_inLoop && writtenLocals.Contains(local))) return kept;
        var number = _values.Get(local);
        if (!writtenLocals.Contains(local)) _kept.Add(local, number);
        return number;
    }

    private void Set(uint local, int number)
    {
        if (writtenLocals.Contains(local)) _values.Set(local, number);
        else _kept[local] = number;
    }

    private uint Local(WasmBodyInstruction instruction)
    {
        var at = instruction.Offset + 1;
        return WasmMergeRead.Unsigned(coreModule, ref at);
    }

    private long Constant(WasmBodyInstruction instruction)
    {
        var at = instruction.Offset + 1;
        return WasmMergeRead.Signed(coreModule, ref at);
    }

    // The instruction that computes a value from the values of up to two numbers, -1 for none.
    private readonly record struct Computation(WasmBodyInstruction Instruction, int First, int Second);
}
