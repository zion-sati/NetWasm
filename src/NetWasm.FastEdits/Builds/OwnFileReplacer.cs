// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.FastEdits.Builds;

/// <summary>Replaces a file that only the user can open. Whoever reads it finds the old one or the new one, and never a part.</summary>
internal static class OwnFileReplacer
{
    public static void Replace(string path, ReadOnlySpan<byte> content)
    {
        var part = path + ".new";
        // Of a build that was stopped.
        File.Delete(part);
        OwnFileWriter.Write(part, content);
        File.Move(part, path, overwrite: true);
    }
}
