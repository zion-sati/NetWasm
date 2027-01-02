// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LoadedCompilerNoteFileRestorer(IFileAttempts attempts) : ILoadedCompilerNoteFileRestorer
{
    private readonly IFileAttempts _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));

    // One that can't come back is missing at the next build, which then doesn't know of the process. This build has told of it.
    public void Restore(string path, LoadedCompilerNoteFile file)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(file);
        _attempts.Try(() => RestoreOnce(path, file));
    }

    private static void RestoreOnce(string path, LoadedCompilerNoteFile file)
    {
        try
        {
            // Moving a file may replace another that comes at the same moment. Making one never does. Without a buffer
            // its content is there in one step right after the file, and on Windows nobody opens it before that.
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, BufferSize = 0 };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = file.Mode;
            using var made = new FileStream(path, options);
            // The user's mask may have cut it.
            if (!OperatingSystem.IsWindows() && file.Mode is { } mode) File.SetUnixFileMode(made.SafeFileHandle, mode);
            made.Write(file.Content.GetValueOrDefault().AsSpan());
        }
        // Another build left one meanwhile.
        catch (IOException) when (File.Exists(path))
        {
        }
    }
}
