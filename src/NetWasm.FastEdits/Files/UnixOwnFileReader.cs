// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Runtime.Versioning;

namespace NetWasm.FastEdits.Files;

/// <summary>
/// Reads a file that only its owner can open, in a folder that only its owner can open. That this process can open them says whose
/// they are.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class UnixOwnFileReader : IOwnFileReader
{
    private const UnixFileMode Others = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

    public OwnFile? Read(string path, int longest)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(longest);
        try
        {
            var folder = new DirectoryInfo(Path.GetDirectoryName(path)!);
            if (folder.LinkTarget is not null || (folder.UnixFileMode & Others) != 0) return null;
            // Nobody else can put a link there after this look.
            if (new FileInfo(path).LinkTarget is not null) return null;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if ((File.GetUnixFileMode(file.SafeFileHandle) & Others) != 0) return null;
            var state = new FileState(file.Length, File.GetLastWriteTimeUtc(file.SafeFileHandle));
            if (state.Size > longest) return null;
            var content = new byte[state.Size];
            file.ReadExactly(content);
            return new([.. content], state);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
