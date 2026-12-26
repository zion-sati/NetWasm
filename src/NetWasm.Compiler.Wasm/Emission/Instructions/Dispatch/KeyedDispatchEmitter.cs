// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

// The keys Low through High, which one case serves.
internal readonly record struct KeyRange(DispatchKey Low, DispatchKey High)
{
    public KeyRange(DispatchKey key)
        : this(key, key)
    {
    }
}

// A choice among cases by a key a local holds: a type id, a function's address, a descriptor's or an enum value. Keys
// compare unsigned, so ranges are disjoint and ordered by their keys as unsigned values; a narrow key's constants are its
// 32 bits. EmitCase(index) writes the code of the case at that index, and EmitFallback the code for a key no range
// holds. Wide keys are 64-bit, as a wasm64 address or a long enum's value is.
internal sealed class KeyedDispatch(
    int keyLocal,
    bool wide,
    ImmutableArray<KeyRange> ranges,
    Action<int> emitCase,
    Action emitFallback)
{
    public int KeyLocal { get; } = keyLocal;

    public bool Wide { get; } = wide;

    public ImmutableArray<KeyRange> Ranges { get; } = ranges;

    public Action<int> EmitCase { get; } = emitCase;

    public Action EmitFallback { get; } = emitFallback;

    // Writes the key where no local holds it, as an object's type id read from its header; each test reads it again.
    public Action<IWasmInstructionWriter>? LoadKey { get; init; }

    // A case per constant, as a test of each in turn writes them: ordered by key, and a repeated key's first case, which
    // a test in turn reaches first, kept.
    public static KeyedDispatch Of(int keyLocal, bool wide, IEnumerable<(long Key, Action Emit)> cases, Action fallback)
    {
        ArgumentNullException.ThrowIfNull(cases);
        var ordered = cases
            .Select(item => (Key: wide ? item.Key : (long)unchecked((uint)item.Key), item.Emit))
            .DistinctBy(item => item.Key)
            .OrderBy(item => unchecked((ulong)item.Key))
            .ToArray();
        return new(keyLocal, wide, [.. ordered.Select(item => new KeyRange(item.Key))],
            index => ordered[index].Emit(), fallback);
    }
}

internal interface IKeyedDispatchEmitter
{
    void Emit(IWasmInstructionWriter code, KeyedDispatch dispatch);

    void Emit(IWasmInstructionWriter code, NumberedDispatch dispatch);

    void Emit(IWasmInstructionWriter code, NumberMembership membership);
}

// A few ranges are tested in turn. More are searched, halving them at each branch, so a key takes a branch per halving
// and one range test, and the code nests as deep as the halvings: a test of each range in turn nests an if per range,
// which grows with the program and runs past the stack of a tool that recurses on each nested if.
internal sealed class KeyedDispatchEmitter(IProgramNumberOrderer numbers) : IKeyedDispatchEmitter
{
    internal const int MinimumSearchedRanges = 4;

    private readonly IProgramNumberOrderer _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public void Emit(IWasmInstructionWriter code, NumberedDispatch dispatch)
    {
        ArgumentNullException.ThrowIfNull(dispatch);
        ImmutableArray<(ProgramNumber Key, Action Emit)> cases = [.. _numbers.Order(dispatch.Cases, static item => item.Key)
            .Where(static item => item.Step != NumberStep.Same).Select(static item => item.Item)];
        Emit(code, new KeyedDispatch(dispatch.KeyLocal, dispatch.Wide, [.. cases.Select(static item => new KeyRange(item.Key))],
            index => cases[index].Emit(), dispatch.EmitFallback));
    }

    // One case for all the numbers, with a range for each run of consecutive ones.
    public void Emit(IWasmInstructionWriter code, NumberMembership membership)
    {
        ArgumentNullException.ThrowIfNull(membership);
        var ranges = new List<KeyRange>();
        foreach (var (number, step) in _numbers.Order(membership.Numbers, static number => number))
        {
            if (step == NumberStep.Apart) ranges.Add(new(number));
            else ranges[^1] = ranges[^1] with { High = number };
        }
        Emit(code, new KeyedDispatch(keyLocal: 0, wide: false, [.. ranges], _ => membership.WhenIn(), membership.WhenOut)
        {
            LoadKey = membership.LoadKey,
        });
    }

    public void Emit(IWasmInstructionWriter code, KeyedDispatch dispatch)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(dispatch);
        if (dispatch.Ranges.Length < MinimumSearchedRanges)
        {
            EmitInTurn(code, dispatch);
            return;
        }
        // The outer block is left once a case has run; the inner one when no range holds the key, for the fallback.
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitSearch(code, dispatch, 0, dispatch.Ranges.Length, 0);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        dispatch.EmitFallback();
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static void EmitInTurn(IWasmInstructionWriter code, KeyedDispatch dispatch)
    {
        for (var index = 0; index < dispatch.Ranges.Length; index++)
        {
            EmitRangeTest(code, dispatch, dispatch.Ranges[index]);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            dispatch.EmitCase(index);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
        }
        dispatch.EmitFallback();
        for (var index = 0; index < dispatch.Ranges.Length; index++)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
    }

    // Ranges start through start + count - 1 within enclosingIfDepth ifs of the search.
    private static void EmitSearch(IWasmInstructionWriter code, KeyedDispatch dispatch, int start, int count, int enclosingIfDepth)
    {
        if (count == 1)
        {
            EmitRangeTest(code, dispatch, dispatch.Ranges[start]);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            dispatch.EmitCase(start);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned(checked((uint)(enclosingIfDepth + 2)))));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned(checked((uint)(enclosingIfDepth + 1)))));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            return;
        }
        var leftCount = count / 2;
        var pivot = start + leftCount;
        EmitComparison(code, dispatch, dispatch.Ranges[pivot].Low, LessThanUnsigned(dispatch));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitSearch(code, dispatch, start, leftCount, enclosingIfDepth + 1);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
        EmitSearch(code, dispatch, pivot, count - leftCount, enclosingIfDepth + 1);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    // Whether the key is in the range: one equality, or one unsigned comparison of its distance from the range's
    // start, which wraps for keys below it.
    private static void EmitRangeTest(IWasmInstructionWriter code, KeyedDispatch dispatch, KeyRange range)
    {
        if (range.Low == range.High)
        {
            EmitComparison(code, dispatch, range.Low, dispatch.Wide ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal);
            return;
        }
        EmitComparison(code, dispatch, range.Low, dispatch.Wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract);
        code.Write(Constant(dispatch, range));
        code.Write(WasmInstruction.NoOperand(LessThanUnsigned(dispatch)));
    }

    private static void EmitComparison(IWasmInstructionWriter code, KeyedDispatch dispatch, DispatchKey value, byte operation)
    {
        if (dispatch.LoadKey is { } load)
            load(code);
        else
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)dispatch.KeyLocal)));
        code.Write(Constant(dispatch, value));
        code.Write(WasmInstruction.NoOperand(operation));
    }

    private static WasmInstruction Constant(KeyedDispatch dispatch, DispatchKey key) => key switch
    {
        { Number: null } => Constant(dispatch, key.Constant),
        { Number: { } number, IsUpperHalf: true } => WasmInstruction.UpperHalfConstant(number, (uint)key.Constant),
        { Number: { } number } => WasmInstruction.Constant(number, dispatch.Wide),
    };

    // How many keys a range has.
    private static WasmInstruction Constant(KeyedDispatch dispatch, KeyRange range) =>
        range is { Low.Number: { } low, High.Number: { } high }
            ? WasmInstruction.LengthConstant(low, high, dispatch.Wide)
            : Constant(dispatch, unchecked(range.High.Constant - range.Low.Constant + 1));

    private static WasmInstruction Constant(KeyedDispatch dispatch, long value) => dispatch.Wide
        ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(value))
        : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(unchecked((int)value)));

    private static byte LessThanUnsigned(KeyedDispatch dispatch) =>
        dispatch.Wide ? WasmOpcodes.I64LessThanUnsigned : WasmOpcodes.I32LessThanUnsigned;
}
