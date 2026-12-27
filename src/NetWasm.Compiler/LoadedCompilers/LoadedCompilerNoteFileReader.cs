// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LoadedCompilerNoteFileReader(IFileAttempts attempts) : ILoadedCompilerNoteFileReader
{
    private const int Longest = 4096;

    private readonly IFileAttempts _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));

    public LoadedCompilerNoteFile? Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        LoadedCompilerNoteFile? file = null;
        return _attempts.Try(() => file = ReadOnce(path)) ? file : new(null, null, null);
    }

    private static LoadedCompilerNoteFile? ReadOnce(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[Longest + 1];
            var content = ImmutableArray.Create(bytes, 0, file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false));
            return new(content, Parse(content), OperatingSystem.IsWindows() ? null : File.GetUnixFileMode(file.SafeFileHandle));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static LoadedCompilerNote? Parse(ImmutableArray<byte> content)
    {
        try
        {
            return content.Length <= Longest && JsonSerializer.Deserialize(content.AsSpan(), LoadedCompilerJsonContext.Default.LoadedCompilerNote) is
            { Name: { Length: LoadedCompilerNote.NameLength } name, Process: { Id: > 0, Started: not null, Program.Length: > 0 } } note &&
                name.All(char.IsAsciiHexDigitLower)
                    ? note
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
