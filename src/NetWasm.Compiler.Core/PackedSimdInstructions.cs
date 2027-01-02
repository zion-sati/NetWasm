// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;

namespace NetWasm.Compiler.Core;

public enum PackedSimdShape
{
    // Vector, scalar and pointer operands in parameter order, then the instruction.
    Simple,
    // As Simple, with a default memory argument.
    Memory,
    // The lane index operand need not be a constant, so these read and write
    // the lane through the vector's storage.
    ExtractLane,
    ReplaceLane,
    LoadLane,
    StoreLane,
    // i8x16.shuffle with its lane indices in a vector, which need not be constant:
    // a check of the indices, then two swizzles, one of each source.
    Shuffle,
}

// The 64-bit-lane form a native-width overload takes on wasm64. Wasm has no
// unsigned 64-bit lane comparisons, so those compare with the sign bit flipped.
public readonly record struct PackedSimdWideInstruction(
    uint Opcode,
    int LaneBytes,
    bool FlipsSign);

// FlipsSign: an unsigned 64-bit lane comparison, which Wasm makes as the signed
// one of both operands with their sign bits flipped.
public readonly record struct PackedSimdInstruction(
    string Name,
    uint Opcode,
    PackedSimdShape Shape,
    int LaneBytes,
    bool SignedLane,
    bool FlipsSign,
    PackedSimdWideInstruction Wide);

// Upstream's System.Runtime.Intrinsics.Wasm.PackedSimd overloads, each one
// Wasm SIMD instruction, keyed by name and parameter kinds.
public static partial class PackedSimdInstructions
{
    public const string DeclaringType = "System.Runtime.Intrinsics.Wasm.PackedSimd";

    public static bool TryGet(MethodDefinitionModel method, out PackedSimdInstruction instruction)
    {
        instruction = default;
        return PackedSimdOverloadKey.TryCreate(method, out var key) &&
            Table.TryGetValue(key, out instruction);
    }

    // Whether the overload's elements or scalars are nint or nuint.
    public static bool IsNativeWidth(MethodSignatureModel signature) =>
        signature.ParameterSignatureTypes.Append(signature.ReturnSignatureType)
            .Select(PackedSimdOverloadKey.Element)
            .Any(name => name is "primitive:nativeint" or "primitive:nativeuint");
}
