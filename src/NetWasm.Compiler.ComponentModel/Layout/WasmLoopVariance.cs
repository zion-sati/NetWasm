// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Answers, for one function body, which instructions of a run can give another result in the next iteration of a loop
/// around them. The others, constants, reads of locals the loop does not write and operations on values that cannot
/// trap, give one result for the whole loop, and the engine computes them once before it.
/// </summary>
internal sealed class WasmLoopVariance
{
    private const byte Block = 0x02;
    private const byte Loop = 0x03;
    private const byte If = 0x04;
    private const byte Try = 0x06;
    private const byte End = 0x0B;
    private const byte Delegate = 0x18;
    private const byte Select = 0x1B;
    private const byte TryTable = 0x1F;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;

    private readonly byte[] _coreModule;
    private readonly IReadOnlyList<WasmBodyInstruction> _instructions;
    // The index of each loop's end by the loop's index; a loop whose end the body lacks ends with the body.
    private readonly Dictionary<int, int> _ends = [];
    // The indices of the instructions that write each local, ascending.
    private readonly Dictionary<uint, List<int>> _writes = [];

    private WasmLoopVariance(byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions) =>
        (_coreModule, _instructions) = (coreModule, instructions);

    public static WasmLoopVariance Of(byte[] coreModule, IReadOnlyList<WasmBodyInstruction> instructions)
    {
        var variance = new WasmLoopVariance(coreModule, instructions);
        var open = new Stack<int>();
        for (var index = 0; index < instructions.Count; index++)
        {
            switch (instructions[index].Opcode)
            {
                case Block or Loop or If or Try or TryTable:
                    open.Push(index);
                    break;
                case End or Delegate when open.TryPop(out var start):
                    variance._ends[start] = index;
                    break;
                case LocalSet or LocalTee:
                    var local = variance.Local(index);
                    if (!variance._writes.TryGetValue(local, out var writes)) variance._writes.Add(local, writes = []);
                    writes.Add(index);
                    break;
            }
        }
        return variance;
    }

    // The indices from first up to end, without end, of the instructions that vary in the loop at the index.
    public List<int> Varying(int loop, int first, int end)
    {
        var varying = new List<int>();
        for (var index = first; index < end; index++)
        {
            if (Varies(loop, index)) varying.Add(index);
        }
        return varying;
    }

    private bool Varies(int loop, int index)
    {
        var opcode = _instructions[index].Opcode;
        return opcode == LocalGet ? Writes(loop, Local(index)) : opcode != Select && !IsPureNumeric(opcode);
    }

    private bool Writes(int loop, uint local)
    {
        if (!_writes.TryGetValue(local, out var writes)) return false;
        var next = ~writes.BinarySearch(loop);
        return next < writes.Count && writes[next] < _ends.GetValueOrDefault(loop, _instructions.Count);
    }

    private uint Local(int index)
    {
        var at = _instructions[index].Offset + 1;
        return WasmMergeRead.Unsigned(_coreModule, ref at);
    }

    // Constants, comparisons, arithmetic and conversions; an integer division or a truncation to an integer can trap.
    private static bool IsPureNumeric(byte opcode) =>
        opcode is >= 0x41 and <= 0xC4 and not (>= 0x6D and <= 0x70 or >= 0x7F and <= 0x82 or >= 0xA8 and <= 0xAB or >= 0xAE and <= 0xB1);
}
