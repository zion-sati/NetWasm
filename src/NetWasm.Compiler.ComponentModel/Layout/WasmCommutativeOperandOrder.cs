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
/// Orders the two operands of each i32 and i64 add, mul, and, or and xor in a final core module by the local each
/// names: a local.get names the local it reads and a subtree that ends in local.tee the local it writes, and the
/// operand with the lower local comes first.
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
            swapped += Order(coreModule, instructions, operands, writes, ref module);
        }
        return new(module ?? coreModule, swapped);
    }

    // Swaps the operands of each operation in one body that the rule orders, in body order, writing into a copy of the
    // module made at the first swap; returns how many it swapped.
    private static int Order(
        byte[] original,
        List<WasmBodyInstruction> instructions,
        List<Operand> stack,
        Dictionary<long, List<int>> writes,
        ref byte[]? module)
    {
        stack.Clear();
        foreach (var offsets in writes.Values) offsets.Clear();
        foreach (var instruction in instructions)
        {
            if (instruction.Opcode is not (LocalSet or LocalTee)) continue;
            var local = (long)Local(original, instruction.Offset);
            if (!writes.TryGetValue(local, out var offsets)) writes.Add(local, offsets = []);
            offsets.Add(instruction.Offset);
        }
        var swapped = 0;
        foreach (var instruction in instructions)
        {
            var opcode = instruction.Opcode;
            if (!WasmStraightLineEffects.TryGet(opcode, out var pops, out var pushes))
            {
                // A value computed across a call, a branch or a block is not followed.
                stack.Clear();
                continue;
            }
            if (IsCommutative(opcode) && stack.Count >= 2 &&
                Swaps(writes, stack[^2], stack[^1], instruction.Offset))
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
            if (pushes == 0) continue;
            var local = opcode is LocalGet or LocalTee ? (long)Local(original, instruction.Offset) : -1;
            stack.Add(new(start, instruction.Next, local, opcode == LocalGet));
        }
        return swapped;
    }

    // Whether the operands of the operation at offset, the first before the second, swap: both name a local, the second
    // names the lower one, one of them is a single local.get the other does not write, and they are the two runs of code
    // right before the operation.
    private static bool Swaps(Dictionary<long, List<int>> writes, Operand first, Operand second, int offset)
    {
        if (first.Start < 0 || second.Start < 0 || first.Local < 0 || second.Local < 0) return false;
        if (first.Local <= second.Local || !(first.IsGet || second.IsGet)) return false;
        if (first.End != second.Start || second.End != offset) return false;
        var (moved, other) = second.IsGet ? (second, first) : (first, second);
        return !Writes(writes, other, moved.Local);
    }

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
    private readonly record struct Operand(int Start, int End, long Local, bool IsGet);
}
