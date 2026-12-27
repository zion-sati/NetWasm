// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class LoadedCompilerNoteWriter : ILoadedCompilerNoteWriter
{
    public void Write(string path, LoadedCompilerNote note)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(note);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var temporary = path + "." + note.Name;
        try
        {
            using (var file = new FileStream(temporary, options))
                JsonSerializer.Serialize(file, note, LoadedCompilerJsonContext.Default.LoadedCompilerNote);
            File.Move(temporary, path, overwrite: true);
        }
        // Its folder is gone, or takes no files.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
