// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class LoadedCompilerNoteWriter : ILoadedCompilerNoteWriter
{
    private const UnixFileMode Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    public void Write(string path, LoadedCompilerNote note)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(note);
        var temporary = path + "." + note.Name;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                // Whoever may build here has to know of the process, also with other rights. The pipe is its user's alone.
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file.SafeFileHandle, Mode);
                JsonSerializer.Serialize(file, note, LoadedCompilerJsonContext.Default.LoadedCompilerNote);
            }
            File.Move(temporary, path, overwrite: true);
        }
        // Its folder is gone, or takes no files.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
