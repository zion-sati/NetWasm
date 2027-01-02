// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>A number array's JavaScript type, and the helper that converts a value to it.</summary>
public sealed record HostNumberArray(string Constructor, HostHelper Convert);

/// <summary>The interop types that cross as a copied typed array.</summary>
public static class HostNumberArrays
{
    private static readonly HostHelper Numbers = new("host-number-arrays.mjs", "toNumbers");
    private static readonly HostHelper BigIntegers = new("host-number-arrays.mjs", "toBigIntegers");

    public static FrozenDictionary<string, HostNumberArray> All { get; } = new Dictionary<string, HostNumberArray>
    {
        ["bytes"] = new("Uint8Array", Numbers),
        ["i8[]"] = new("Int8Array", Numbers),
        ["i16[]"] = new("Int16Array", Numbers),
        ["u16[]"] = new("Uint16Array", Numbers),
        ["i32[]"] = new("Int32Array", Numbers),
        ["u32[]"] = new("Uint32Array", Numbers),
        ["i64[]"] = new("BigInt64Array", BigIntegers),
        ["u64[]"] = new("BigUint64Array", BigIntegers),
        ["f32[]"] = new("Float32Array", Numbers),
        ["f64[]"] = new("Float64Array", Numbers),
    }.ToFrozenDictionary(StringComparer.Ordinal);
}

/// <summary>The interop types of a span, each with the typed array JavaScript gets over its elements.</summary>
public static class HostMemoryViews
{
    public static FrozenDictionary<string, string> All { get; } = new Dictionary<string, string>
    {
        ["u8-view"] = "Uint8Array",
        ["i8-view"] = "Int8Array",
        ["i16-view"] = "Int16Array",
        ["u16-view"] = "Uint16Array",
        ["i32-view"] = "Int32Array",
        ["u32-view"] = "Uint32Array",
        ["i64-view"] = "BigInt64Array",
        ["u64-view"] = "BigUint64Array",
        ["f32-view"] = "Float32Array",
        ["f64-view"] = "Float64Array",
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
