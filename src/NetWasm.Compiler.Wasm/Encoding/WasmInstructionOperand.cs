// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Encoding;

#pragma warning disable CA1720 // Factory names intentionally describe WebAssembly value encodings.
/// <summary>
/// Immutable operand data carried by a <see cref="WasmInstruction"/> command.
/// </summary>
public sealed record WasmInstructionOperand
{
    private WasmInstructionOperand(
        WasmInstructionOperandShape shape,
        byte byteValue = 0,
        uint unsignedValue = 0,
        int signedValue = 0,
        long signed64Value = 0,
        float float32Value = 0,
        double float64Value = 0,
        ImmutableArray<byte> bytes = default,
        uint alignment = 0,
        uint offset = 0,
        uint third = 0,
        byte blockTypeValue = 0,
        uint tagIndex = 0,
        uint labelDepth = 0,
        ImmutableArray<uint> branchTableTargets = default,
        uint branchTableDefault = 0,
        NumberConstant? number = null)
    {
        Shape = shape;
        ByteValue = byteValue;
        UnsignedValue = unsignedValue;
        SignedValue = signedValue;
        Signed64Value = signed64Value;
        Float32Value = float32Value;
        Float64Value = float64Value;
        Bytes = bytes.IsDefault ? ImmutableArray<byte>.Empty : bytes;
        Alignment = alignment;
        Offset = offset;
        Third = third;
        BlockTypeValue = blockTypeValue;
        TagIndex = tagIndex;
        LabelDepth = labelDepth;
        BranchTableTargets = branchTableTargets.IsDefault
            ? ImmutableArray<uint>.Empty
            : branchTableTargets;
        BranchTableDefault = branchTableDefault;
        Number = number;
    }

    public WasmInstructionOperandShape Shape { get; }

    public byte ByteValue { get; }

    public uint UnsignedValue { get; }

    public int SignedValue { get; }

    public long Signed64Value { get; }

    public float Float32Value { get; }

    public double Float64Value { get; }

    public ImmutableArray<byte> Bytes { get; }

    public uint Alignment { get; }

    public uint Offset { get; }

    public uint Third { get; }

    public byte BlockTypeValue { get; }

    public uint TagIndex { get; }

    public uint LabelDepth { get; }

    public ImmutableArray<uint> BranchTableTargets { get; }

    public uint BranchTableDefault { get; }

    // What the constant is made of, for one that has numbers of the program in it.
    public NumberConstant? Number { get; }

    public static WasmInstructionOperand None { get; } =
        new(WasmInstructionOperandShape.None);

    // The operands of block types and of small immediates (locals, labels, constants, functions low in the index space)
    // are shared: an operand is immutable and compares by value, and a body allocated one for nearly every instruction,
    // about 6 GB of the issue-253 three-app's O0 emission.
    private const int SharedImmediates = 1024;
    private static readonly WasmInstructionOperand[] BlockTypes = [.. Enumerable.Range(0, byte.MaxValue + 1)
        .Select(value => new WasmInstructionOperand(WasmInstructionOperandShape.BlockType, blockTypeValue: (byte)value))];
    private static readonly WasmInstructionOperand[] Unsigneds = [.. Enumerable.Range(0, SharedImmediates)
        .Select(value => new WasmInstructionOperand(WasmInstructionOperandShape.UnsignedLeb128, unsignedValue: (uint)value))];
    private static readonly WasmInstructionOperand[] Signeds = [.. Enumerable.Range(0, SharedImmediates)
        .Select(value => new WasmInstructionOperand(WasmInstructionOperandShape.SignedLeb128, signedValue: value))];

    public static WasmInstructionOperand BlockType(byte value) => BlockTypes[value];

    public static WasmInstructionOperand Unsigned(uint value) =>
        value < SharedImmediates
            ? Unsigneds[value]
            : new(WasmInstructionOperandShape.UnsignedLeb128, unsignedValue: value);

    public static WasmInstructionOperand Signed(int value) =>
        (uint)value < SharedImmediates
            ? Signeds[value]
            : new(WasmInstructionOperandShape.SignedLeb128, signedValue: value);

    public static WasmInstructionOperand Signed64(long value) =>
        new(WasmInstructionOperandShape.SignedLeb12864, signed64Value: value);

    public static WasmInstructionOperand Signed(NumberConstant number)
    {
        ArgumentNullException.ThrowIfNull(number);
        return new(WasmInstructionOperandShape.SignedLeb128, signedValue: checked((int)number.Value), number: number);
    }

    public static WasmInstructionOperand Signed64(NumberConstant number)
    {
        ArgumentNullException.ThrowIfNull(number);
        return new(WasmInstructionOperandShape.SignedLeb12864, signed64Value: number.Value, number: number);
    }

    public static WasmInstructionOperand Float32(float value) =>
        new(WasmInstructionOperandShape.Float32, float32Value: value);

    public static WasmInstructionOperand Float64(double value) =>
        new(WasmInstructionOperandShape.Float64, float64Value: value);

    public static WasmInstructionOperand FromBytes(ReadOnlySpan<byte> value) =>
        new(WasmInstructionOperandShape.Bytes, bytes: ImmutableArray.Create(value.ToArray()));

    public static WasmInstructionOperand Memory(uint alignment, uint offset) =>
        new(
            WasmInstructionOperandShape.MemoryArgument,
            alignment: alignment,
            offset: offset);

    public static WasmInstructionOperand Prefixed(uint subopcode) =>
        new(
            WasmInstructionOperandShape.PrefixedUnsignedLeb128,
            unsignedValue: subopcode);

    public static WasmInstructionOperand PrefixedPair(uint first, uint second) =>
        new(
            WasmInstructionOperandShape.PrefixedUnsignedLeb128Pair,
            alignment: first,
            offset: second);

    public static WasmInstructionOperand PrefixedTriple(
        uint first,
        uint second,
        uint third) =>
        new(
            WasmInstructionOperandShape.PrefixedUnsignedLeb128Triple,
            alignment: first,
            offset: second,
            third: third);

    // A SIMD lane load or store: its subopcode, the memory argument's alignment
    // and offset, then the lane.
    public static WasmInstructionOperand PrefixedMemoryLane(
        uint subopcode,
        uint alignment,
        uint offset,
        byte lane) =>
        new(
            WasmInstructionOperandShape.PrefixedMemoryLane,
            byteValue: lane,
            alignment: subopcode,
            offset: alignment,
            third: offset);

    public static WasmInstructionOperand TryTableCatch(
        byte blockType,
        uint tagIndex,
        uint labelDepth) =>
        new(
            WasmInstructionOperandShape.TryTableCatch,
            blockTypeValue: blockType,
            tagIndex: tagIndex,
            labelDepth: labelDepth);

    public static WasmInstructionOperand TryTableCatchAll(
        byte blockType,
        uint labelDepth) =>
        new(
            WasmInstructionOperandShape.TryTableCatch,
            byteValue: 2,
            blockTypeValue: blockType,
            labelDepth: labelDepth);

    public static WasmInstructionOperand TryTableCatchAllRef(
        byte blockType,
        uint labelDepth) =>
        new(
            WasmInstructionOperandShape.TryTableCatch,
            byteValue: 3,
            blockTypeValue: blockType,
            labelDepth: labelDepth);

    public static WasmInstructionOperand BranchTable(
        ImmutableArray<uint> targets,
        uint defaultTarget)
    {
        if (targets.IsDefault)
        {
            throw new ArgumentException(
                "Branch-table targets must be initialized.",
                nameof(targets));
        }

        return new(
            WasmInstructionOperandShape.BranchTable,
            branchTableTargets: targets,
            branchTableDefault: defaultTarget);
    }
}
#pragma warning restore CA1720
