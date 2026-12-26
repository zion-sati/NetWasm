// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a scalar where it is used, with a conversion the engine compiles in place or none where one is enough.</summary>
public sealed class ScalarHostValueLifter : IHostValueLifter
{
    // A Wasm i32 arrives signed, and a narrower type takes its own bits of it.
    public HostExpression? Lift(string type, string value) => type switch
    {
        "bool" => new($"{value} !== 0"),
        "i8" => new($"{value} << 24 >> 24"),
        "u8" => new($"{value} & 255"),
        "char" => new($"String.fromCharCode({value} & 65535)"),
        "i16" => new($"{value} << 16 >> 16"),
        "u16" => new($"{value} & 65535"),
        "u32" => new($"{value} >>> 0"),
        "u64" => new($"BigInt.asUintN(64, {value})"),
        "i52" => new($"safeNumber({value})", [new("interop-safe-number.mjs", "safeNumber")]),
        "date" => new($"new Date({value})"),
        "i32" or "i64" or "f32" or "f64" => new(value),
        _ => null,
    };
}
