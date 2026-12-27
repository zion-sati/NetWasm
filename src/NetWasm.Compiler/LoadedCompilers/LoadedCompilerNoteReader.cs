// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LoadedCompilerNoteReader : ILoadedCompilerNoteReader
{
    private const int Longest = 4096;

    public LoadedCompilerNote? Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[Longest + 1];
            var length = file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            return length <= Longest && JsonSerializer.Deserialize(bytes.AsSpan(0, length), LoadedCompilerJsonContext.Default.LoadedCompilerNote) is
            { Name: { Length: LoadedCompilerNote.NameLength } name, Process: { Id: > 0, Program.Length: > 0 } } note &&
                name.All(char.IsAsciiHexDigitLower)
                    ? note
                    : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
