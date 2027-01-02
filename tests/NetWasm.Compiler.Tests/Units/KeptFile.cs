// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Units;

// A file a compile kept, without the stamps it ends in: its compile's and, for the facts, those of the units and of the analyzed program.
internal static class KeptFile
{
    public static byte[] Read(string path) => File.ReadAllBytes(path)[..^Stamps(path)];

    // Other bytes under the stamps the file has.
    public static void Write(string path, byte[] bytes) => File.WriteAllBytes(path, [.. bytes, .. File.ReadAllBytes(path)[^Stamps(path)..]]);

    private static int Stamps(string path) => UnitCompileStamp.Size * (Path.GetFileName(path) == "facts.bin" ? 3 : 1);
}
