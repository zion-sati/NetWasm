// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Finds the function that reads a scalar from memory at its own width.</summary>
public sealed class ScalarHostReaderFinder : IHostHelperFinder
{
    public HostHelper? Find(string type) => type switch
    {
        "bool" => Read("readBool"),
        "i8" => Read("readI8"),
        "u8" => Read("readU8"),
        "char" => Read("readChar"),
        "i16" => Read("readI16"),
        "u16" => Read("readU16"),
        "i32" => Read("readI32"),
        "u32" => Read("readU32"),
        "i64" => Read("readI64"),
        "u64" => Read("readU64"),
        "i52" => Read("readI52"),
        "f32" => Read("readF32"),
        "f64" => Read("readF64"),
        "date" => Read("readDate"),
        _ => null,
    };

    private static HostHelper Read(string name) => new("host-value-reading.mjs", name);
}
