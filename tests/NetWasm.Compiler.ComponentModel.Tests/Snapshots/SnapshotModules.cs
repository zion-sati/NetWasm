// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Compiler.ComponentModel.Tests.Snapshots;

// Core modules, by hand, with only the sections a startup snapshot reads.
internal static class SnapshotModules
{
    public const byte TypeSection = 1;
    public const byte MemorySection = 5;
    public const byte ExportSection = 7;

    public static byte[] Module(params byte[][] sections) =>
        [0, 0x61, 0x73, 0x6d, 1, 0, 0, 0, .. sections.SelectMany(section => section)];

    public static byte[] Section(byte id, params byte[] payload) => [id, (byte)payload.Length, .. payload];

    // Functions 0, 1, ... under the names, after a memory.
    public static byte[] Exports(params string[] functions) => Section(ExportSection,
        [(byte)(functions.Length + 1), .. Export("cm32p2_memory", 2, 0),
            .. functions.SelectMany((name, index) => Export(name, 0, (byte)index))]);

    public static byte[] Export(string name, byte kind, byte index) =>
        [(byte)name.Length, .. Encoding.UTF8.GetBytes(name), kind, index];
}
