// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal static class EndReasonPath
{
    // Beside the note that named the process, which may be gone by then.
    public static string Of(string notePath) => Path.ChangeExtension(notePath, ".ended.txt");

    // The last one that was told stays, for whoever wants to report it.
    public static string ToldOf(string notePath) => Path.ChangeExtension(notePath, ".ended-told.txt");
}
