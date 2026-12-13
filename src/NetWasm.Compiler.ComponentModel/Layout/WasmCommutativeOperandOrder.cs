// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public interface IWasmCommutativeOperandOrder
{
    WasmCommutativeOperandOrderResult Order(byte[] coreModule);
}

// The module with its operands ordered, and how many operations had theirs swapped.
public sealed record WasmCommutativeOperandOrderResult(byte[] Module, int Swapped);

/// <summary>
/// Orders the two operands of each i32 and i64 add, mul, and, or and xor in a final core module. Where the result is
/// set or teed straight back to a local and the first operand gets the value the innermost loop carries in that local,
/// the operands stay. Otherwise they go by the local each names: a local.get names the local it reads and a subtree
/// that ends in local.tee the local it writes, and the operand with the lower local comes first.
/// </summary>
/// <remarks>
/// <para>
/// The reason. The engine numbers values without commuting operands, so <c>a + b</c> and <c>b + a</c> are two values
/// to it. wasm-opt orders a commutative operation's operands by kind, a local.get after a local.tee, and two
/// local.gets by index, so where one address is computed with a tee and another, equal one with a get of the same
/// local, as in <c>a[k] = a[k] + v</c> whose index sets a local the load then reads, the two come out in opposite
/// orders: the engine computes the address twice and loads, adds and stores where it would add to memory in one
/// instruction. Whether a set has become a tee by wasm-opt's last ordering depends on everything else in the function,
/// so any change elsewhere can turn one into the other. With a tee counted as the local it sets, equal addresses come
/// out in one order.
/// </para>
/// <para>
/// The accumulator. An x64 add, multiply, and, or or xor writes its result over its first operand, so the engine
/// gives the result the first operand's register. In <c>s = s ^ b</c> in a loop that carries s, with s first the new s
/// takes the old one's register, which the assignment frees; with b first the new s lands in b's, and the loop copies
/// it back into s's register on every iteration. So the lower-local order leaves a get of the local the result goes to
/// in first place, whatever the other operand names, when it reads the value the innermost loop carries in: nothing in
/// that loop writes the local before it. It does not move one there: which register the engine gives each value of a
/// loop depends on all of them, and moving the accumulator can cost the loop more moves elsewhere than the copy it
/// saves, so an accumulator that wasm-opt put second stays second. A local that the loop wrote earlier holds a value of
/// this iteration, often an unrelated one wasm-opt gave the same local, so it is no accumulator and goes by its local.
/// An engine that writes results to a third register runs either order alike.
/// </para>
/// <para>
/// The rule. An operation's operands swap only when one of them is a single local.get and the other does not write
/// that local anywhere in its subtree, so that reading it before or after the other changes nothing; float operations,
/// whose results can depend on order, stay. Only straight-line code is followed: an operand that a call, a branch, a
/// block or a prefixed instruction computes, or that is not right before its operation, stays where it is. A swap
/// exchanges two adjacent runs of such instructions, so no body changes size and no control instruction or call
/// moves. It runs after the last wasm-opt pass, which would order the operands back.
/// </para>
/// </remarks>
public sealed class WasmCommutativeOperandOrder : IWasmCommutativeOperandOrder
{
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte End = 0x0B;
    private const byte DelegateOp = 0x18;
    private const byte TryTable = 0x1F;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;

    public WasmCommutativeOperandOrderResult Order(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        foreach (var section in parsed.CustomSections)
        {
            var at = section.Start;
            var name = WasmMergeRead.Name(coreModule, ref at);
            if (name.StartsWith(".debug_", StringComparison.Ordinal) ||
                name.StartsWith("metadata.code.", StringComparison.Ordinal) || name == "sourceMappingURL")
            {
                throw WasmMergeRead.Invalid(
                    $"a core module holds the '{name}' section, whose code offsets the operand order would move");
            }
        }
        byte[]? module = null;
        var swapped = 0;
        var instructions = new List<WasmBodyInstruction>();
        var operands = new List<Operand>();
        var carried = new LoopCarriedLocals();
        var writes = new Dictionary<long, List<int>>();
        foreach (var body in parsed.Bodies)
        {
            instructions.Clear();
            var last = -1;
            var lastOpcode = (byte)0;
            WasmExpressionRemapper.Walk(coreModule, body.Start, body.Length, (offset, opcode) =>
            {
                if (last >= 0) instructions.Add(new(last, offset, lastOpcode));
                (last, lastOpcode) = (offset, opcode);
            });
            if (last >= 0) instructions.Add(new(last, body.Start + body.Length, lastOpcode));
            swapped += Order(coreModule, instructions, operands, carried, writes, ref module);
        }
        return new(module ?? coreModule, swapped);
    }

    // Swaps the operands of each operation in one body that the rule orders, in body order, writing into a copy of the
    // module made at the first swap; returns how many it swapped.
    private static int Order(
        byte[] original,
        List<WasmBodyInstruction> instructions,
        List<Operand> stack,
        LoopCarriedLocals carried,
        Dictionary<long, List<int>> writes,
        ref byte[]? module)
    {
        stack.Clear();
        carried.Clear();
        foreach (var offsets in writes.Values) offsets.Clear();
        foreach (var instruction in instructions)
        {
            if (instruction.Opcode is not (LocalSet or LocalTee)) continue;
            var local = (long)Local(original, instruction.Offset);
            if (!writes.TryGetValue(local, out var offsets)) writes.Add(local, offsets = []);
            offsets.Add(instruction.Offset);
        }
        var swapped = 0;
        for (var index = 0; index < instructions.Count; index++)
        {
            var instruction = instructions[index];
            var opcode = instruction.Opcode;
            if (!WasmStraightLineEffects.TryGet(opcode, out var pops, out var pushes))
            {
                // A value computed across a call, a branch or a block is not followed.
                stack.Clear();
                carried.Nest(opcode, instruction.Offset);
                continue;
            }
            if (IsCommutative(opcode) && stack.Count >= 2 &&
                Swaps(writes, stack[^2], stack[^1], instruction.Offset, ResultLocal(original, instructions, index)))
            {
                module ??= (byte[])original.Clone();
                Swap(module, stack[^2].Start, stack[^1].Start, instruction.Offset);
                swapped++;
            }
            var start = instruction.Offset;
            for (var pop = 0; pop < pops; pop++)
            {
                start = stack.Count > 0 && start >= 0 ? stack[^1].Start : -1;
                if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
            }
            var local = opcode is LocalGet or LocalSet or LocalTee ? (long)Local(original, instruction.Offset) : -1;
            if (opcode is LocalSet or LocalTee) carried.Write(local, instruction.Offset);
            if (pushes == 0) continue;
            var isGet = opcode == LocalGet;
            stack.Add(new(start, instruction.Next, local, isGet, isGet && carried.Carries(local)));
        }
        return swapped;
    }

    // Whether the operands of the operation at offset, the first before the second, swap. Both are the two runs of
    // code right before the operation, and the first was followed from its start: the second always was, since
    // following it back past its start would have taken the first off the stack. They stay when the first is the
    // accumulator; otherwise the second goes first when both name a local, the second names the lower one, and one of
    // them is a single local.get the other does not write.
    private static bool Swaps(
        Dictionary<long, List<int>> writes, Operand first, Operand second, int offset, long result)
    {
        if (first.Start < 0) return false;
        if (first.End != second.Start || second.End != offset) return false;
        if (IsAccumulator(first, result)) return false;
        if (first.Local < 0 || second.Local < 0) return false;
        if (first.Local <= second.Local || !(first.IsGet || second.IsGet)) return false;
        var (moved, other) = second.IsGet ? (second, first) : (first, second);
        return !Writes(writes, other, moved.Local);
    }

    // Whether the operand gets the local the result goes to and reads the value the innermost loop carries in.
    private static bool IsAccumulator(Operand operand, long result) => operand.Carried && operand.Local == result;

    // The local the instruction after the operation at index sets or tees, or -1.
    private static long ResultLocal(byte[] module, List<WasmBodyInstruction> instructions, int index) =>
        index + 1 < instructions.Count && instructions[index + 1].Opcode is LocalSet or LocalTee
            ? Local(module, instructions[index + 1].Offset)
            : -1;

    // Whether the operand's code sets or tees the local: the body's first write of it at or after the operand's start
    // comes before its end.
    private static bool Writes(Dictionary<long, List<int>> writes, Operand operand, long local)
    {
        if (!writes.TryGetValue(local, out var offsets)) return false;
        var index = offsets.BinarySearch(operand.Start);
        if (index < 0) index = ~index;
        return index < offsets.Count && offsets[index] < operand.End;
    }

    // Exchanges the run from first to second with the run from second to end.
    private static void Swap(byte[] module, int first, int second, int end)
    {
        var moved = module.AsSpan(first, end - first).ToArray();
        var split = second - first;
        moved.AsSpan(split).CopyTo(module.AsSpan(first));
        moved.AsSpan(0, split).CopyTo(module.AsSpan(first + end - second));
    }

    private static uint Local(byte[] module, int offset)
    {
        var at = offset + 1;
        return WasmMergeRead.Unsigned(module, ref at);
    }

    private static bool IsCommutative(byte opcode) => opcode is
        0x6A or 0x6C or 0x71 or 0x72 or 0x73 or // i32 add, mul, and, or, xor
        0x7C or 0x7E or 0x83 or 0x84 or 0x85; // i64 add, mul, and, or, xor

    // A value on the stack: the run of straight-line code that computes it, from Start (or -1 when it was not followed)
    // to End, and the local it names (or -1): the one a local.get reads or the one a local.tee at its end writes.
    // Carried tells whether it is a local.get that reads the value the innermost loop around it carries in.
    private readonly record struct Operand(int Start, int End, long Local, bool IsGet, bool Carried);

    // Follows one body in order and tells whether a local still holds the value the innermost loop around the current
    // instruction carried in: nothing in that loop has written it yet. It keeps the start of the innermost loop at each
    // open level and the offset of each local's last write, so each instruction costs a constant.
    private sealed class LoopCarriedLocals
    {
        private readonly List<int> _loopStarts = [];
        private readonly Dictionary<long, int> _lastWrites = [];

        public void Clear()
        {
            _loopStarts.Clear();
            _lastWrites.Clear();
        }

        // A block, loop, if or try opens a level that inherits the loop around it (or -1 outside every loop), a loop
        // starting its own, and an end or delegate closes one.
        public void Nest(byte opcode, int offset)
        {
            if (opcode is Block or Loop or If or Try or TryTable)
            {
                _loopStarts.Add(opcode == Loop ? offset : _loopStarts.Count > 0 ? _loopStarts[^1] : -1);
            }
            else if (opcode is End or DelegateOp && _loopStarts.Count > 0)
            {
                _loopStarts.RemoveAt(_loopStarts.Count - 1);
            }
        }

        public void Write(long local, int offset) => _lastWrites[local] = offset;

        public bool Carries(long local)
        {
            var loopStart = _loopStarts.Count > 0 ? _loopStarts[^1] : -1;
            return loopStart >= 0 && (!_lastWrites.TryGetValue(local, out var write) || write < loopStart);
        }
    }
}
