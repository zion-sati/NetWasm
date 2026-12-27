// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;

namespace NetWasm.FastEdits.HandOvers;

internal static class EditFolderName
{
    // As nwc takes it.
    public const int Length = 32;

    public static bool Is(string name) => name.Length == Length && name.All(char.IsAsciiHexDigitLower);
}
