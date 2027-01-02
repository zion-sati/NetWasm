// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Finds the function that stores a scalar's Wasm value where the program reads a result.</summary>
public sealed class ScalarHostStoreFinder : IHostHelperFinder
{
    public HostHelper? Find(string type) => type switch
    {
        "bool" or "i8" or "u8" or "char" or "i16" or "u16" or "i32" or "u32" => Store("writeI32"),
        "i64" or "u64" or "i52" => Store("writeI64"),
        "f32" => Store("writeF32"),
        "f64" or "date" => Store("writeF64"),
        _ => null,
    };

    private static HostHelper Store(string name) => new("host-result-writing.mjs", name);
}
