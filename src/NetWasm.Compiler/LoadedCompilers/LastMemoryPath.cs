// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal static class LastMemoryPath
{
    // Beside the note that names the process, which goes with it. This one stays for the next.
    public static string Of(string notePath) => Path.ChangeExtension(notePath, ".memory");
}
