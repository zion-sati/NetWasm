// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public sealed class ScalarHostFunctionLowerer : IHostHelperFinder
{
    public HostHelper? Find(string type) => type switch
    {
        "bool" => Lower("lowerBool"),
        "i8" => Lower("lowerI8"),
        "u8" => Lower("lowerU8"),
        "char" => Lower("lowerChar"),
        "i16" => Lower("lowerI16"),
        "u16" => Lower("lowerU16"),
        "i32" => Lower("lowerI32"),
        "u32" => Lower("lowerU32"),
        "i64" => Lower("lowerI64"),
        "u64" => Lower("lowerU64"),
        "i52" => Lower("lowerI52"),
        "f32" => Lower("lowerF32"),
        "f64" => Lower("lowerF64"),
        "date" => Lower("lowerDate"),
        _ => null,
    };

    private static HostHelper Lower(string name) => new("interop-scalar-lowering.mjs", name);
}
