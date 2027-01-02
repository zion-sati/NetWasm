// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;

namespace NetWasm.Compiler.Core;

public readonly record struct RelaxedSimdInstruction(string Name, uint Opcode);

// .NET 12's System.Runtime.Intrinsics.Wasm.RelaxedSimd overloads, each the relaxed SIMD instruction its documentation
// names, with the operands in parameter order.
public static class RelaxedSimdInstructions
{
    public const string DeclaringType = "System.Runtime.Intrinsics.Wasm.RelaxedSimd";

    private static readonly FrozenDictionary<string, RelaxedSimdInstruction> Table =
        new Dictionary<string, RelaxedSimdInstruction>
        {
            ["SwizzleNative(v:i1,v:i1)"] = new("i8x16.relaxed_swizzle", 0x100),
            ["SwizzleNative(v:u1,v:u1)"] = new("i8x16.relaxed_swizzle", 0x100),
            ["ConvertToInt32Native(v:f4)"] = new("i32x4.relaxed_trunc_f32x4_s", 0x101),
            ["ConvertToUInt32Native(v:f4)"] = new("i32x4.relaxed_trunc_f32x4_u", 0x102),
            ["ConvertToInt32Native(v:f8)"] = new("i32x4.relaxed_trunc_f64x2_s_zero", 0x103),
            ["ConvertToUInt32Native(v:f8)"] = new("i32x4.relaxed_trunc_f64x2_u_zero", 0x104),
            ["MultiplyAddEstimate(v:f4,v:f4,v:f4)"] = new("f32x4.relaxed_madd", 0x105),
            ["MultiplyAddNegatedEstimate(v:f4,v:f4,v:f4)"] = new("f32x4.relaxed_nmadd", 0x106),
            ["MultiplyAddEstimate(v:f8,v:f8,v:f8)"] = new("f64x2.relaxed_madd", 0x107),
            ["MultiplyAddNegatedEstimate(v:f8,v:f8,v:f8)"] = new("f64x2.relaxed_nmadd", 0x108),
            ["LaneSelectNative(v:i1,v:i1,v:i1)"] = new("i8x16.relaxed_laneselect", 0x109),
            ["LaneSelectNative(v:u1,v:u1,v:u1)"] = new("i8x16.relaxed_laneselect", 0x109),
            ["LaneSelectNative(v:i2,v:i2,v:i2)"] = new("i16x8.relaxed_laneselect", 0x10a),
            ["LaneSelectNative(v:u2,v:u2,v:u2)"] = new("i16x8.relaxed_laneselect", 0x10a),
            ["LaneSelectNative(v:i4,v:i4,v:i4)"] = new("i32x4.relaxed_laneselect", 0x10b),
            ["LaneSelectNative(v:u4,v:u4,v:u4)"] = new("i32x4.relaxed_laneselect", 0x10b),
            ["LaneSelectNative(v:i8,v:i8,v:i8)"] = new("i64x2.relaxed_laneselect", 0x10c),
            ["LaneSelectNative(v:u8,v:u8,v:u8)"] = new("i64x2.relaxed_laneselect", 0x10c),
            ["MinNative(v:f4,v:f4)"] = new("f32x4.relaxed_min", 0x10d),
            ["MaxNative(v:f4,v:f4)"] = new("f32x4.relaxed_max", 0x10e),
            ["MinNative(v:f8,v:f8)"] = new("f64x2.relaxed_min", 0x10f),
            ["MaxNative(v:f8,v:f8)"] = new("f64x2.relaxed_max", 0x110),
            ["MultiplyRoundedQ15Native(v:i2,v:i2)"] = new("i16x8.relaxed_q15mulr_s", 0x111),
            ["DotProductNative(v:i1,v:u1)"] = new("i16x8.relaxed_dot_i8x16_i7x16_s", 0x112),
            ["DotProductAddNative(v:i1,v:u1,v:i4)"] = new("i32x4.relaxed_dot_i8x16_i7x16_add_s", 0x113),
        }.ToFrozenDictionary(System.StringComparer.Ordinal);

    public static bool TryGet(MethodDefinitionModel method, out RelaxedSimdInstruction instruction)
    {
        instruction = default;
        return PackedSimdOverloadKey.TryCreate(method, out var key) && Table.TryGetValue(key, out instruction);
    }
}
