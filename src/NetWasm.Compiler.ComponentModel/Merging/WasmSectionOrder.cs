// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Merging;

// Where a module's sections go. Most follow their numbers: the tag section (13) sits between memory and global, and data
// count (12) between element and code. A custom section (0) goes anywhere.
internal static class WasmSectionOrder
{
    public static bool Follows(byte section, byte other) => section != 0 && Order(section) > Order(other);

    private static int Order(byte section) => section switch
    {
        13 => 55,
        12 => 95,
        _ => section * 10,
    };
}
