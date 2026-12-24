// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

// One body as WasmLoopBodyWriter writes it: the instructions so far, and the locals its exits need.
internal sealed class WasmRewrittenLoopBody
{
    private const byte If = 0x04;
    private const byte End = 0x0B;
    private const byte Br = 0x0C;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte EmptyBlockType = 0x40;
    private const byte I32 = 0x7F;

    private readonly byte[] _module;
    private readonly WasmMergeSink _out;
    private readonly uint _firstNewLocal;
    private readonly List<WasmValueType> _newLocals = [];
    private readonly Dictionary<WasmValueType, List<uint>> _valueLocals = [];
    private uint? _condition;

    public WasmRewrittenLoopBody(byte[] module, int capacity, uint firstNewLocal)
    {
        _module = module;
        _out = new(capacity);
        _firstNewLocal = firstNewLocal;
    }

    public int Length => _out.Length;

    public ReadOnlySpan<byte> Written => _out.Written;

    public void Instructions(IReadOnlyList<WasmBodyInstruction> instructions, WasmLoopBodyPlan plan)
    {
        var skipUntil = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Offset < skipUntil) continue;
            if (plan.Removals.TryGetValue(instruction.Offset, out var end))
            {
                skipUntil = end;
                continue;
            }
            if (plan.Insertions.TryGetValue(instruction.Offset, out var test)) _out.Write(test);
            if (plan.Exits.TryGetValue(instruction.Offset, out var exit)) Exit(exit);
            else _out.Write(_module.AsSpan(instruction.Offset, instruction.Next - instruction.Offset));
        }
    }

    // br_if L as an if arm only it enters: if; br L+1; end. The values it carries reach its target through locals and
    // stay on the stack for the code after it, as br_if leaves them.
    private void Exit(WasmLoopExit exit)
    {
        if (exit.Carried.Length == 0)
        {
            Branch(exit.Label, []);
            return;
        }
        var condition = _condition ??= NewLocal(new(I32));
        var values = new uint[exit.Carried.Length];
        var used = new Dictionary<WasmValueType, int>();
        for (var index = 0; index < values.Length; index++)
        {
            var type = exit.Carried[index];
            used.TryGetValue(type, out var occurrence);
            used[type] = occurrence + 1;
            values[index] = ValueLocal(type, occurrence);
        }
        Local(LocalSet, condition);
        if (values.Length == 1)
        {
            Local(LocalTee, values[0]);
        }
        else
        {
            for (var index = values.Length - 1; index >= 0; index--) Local(LocalSet, values[index]);
            foreach (var value in values) Local(LocalGet, value);
        }
        Local(LocalGet, condition);
        Branch(exit.Label, values);
    }

    private void Branch(uint label, uint[] values)
    {
        _out.Byte(If);
        _out.Byte(EmptyBlockType);
        foreach (var value in values) Local(LocalGet, value);
        _out.Byte(Br);
        _out.Unsigned(checked(label + 1));
        _out.Byte(End);
    }

    // The local for the occurrence-th value of a type an exit carries; exits share them, as each uses its own only
    // between its br_if and its branch.
    private uint ValueLocal(WasmValueType type, int occurrence)
    {
        if (!_valueLocals.TryGetValue(type, out var locals)) _valueLocals[type] = locals = [];
        while (locals.Count <= occurrence) locals.Add(NewLocal(type));
        return locals[occurrence];
    }

    private uint NewLocal(WasmValueType type)
    {
        _newLocals.Add(type);
        return checked(_firstNewLocal + (uint)_newLocals.Count - 1);
    }

    private void Local(byte opcode, uint index)
    {
        _out.Byte(opcode);
        _out.Unsigned(index);
    }

    // The body's local declarations, then the new locals, one group for each run of one type.
    public void Locals(WasmMergeSink sink, int start, int instructions, uint groups)
    {
        var runs = new List<(WasmValueType Type, uint Count)>();
        foreach (var type in _newLocals)
        {
            if (runs.Count > 0 && runs[^1].Type == type) runs[^1] = (type, runs[^1].Count + 1);
            else runs.Add((type, 1));
        }
        var at = start;
        WasmMergeRead.Unsigned(_module, ref at);
        sink.Unsigned(checked(groups + (uint)runs.Count));
        sink.Write(_module.AsSpan(at, instructions - at));
        foreach (var (type, count) in runs)
        {
            sink.Unsigned(count);
            type.Write(sink);
        }
    }
}
