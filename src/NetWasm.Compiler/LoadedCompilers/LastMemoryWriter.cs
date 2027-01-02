// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LastMemoryWriter(Func<long> held) : ILastMemoryWriter
{
    private readonly Func<long> _held = held ?? throw new ArgumentNullException(nameof(held));

    public void Write(string notePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var path = LastMemoryPath.Of(notePath);
        var part = path + ".new";
        try
        {
            // Of a process that was killed.
            File.Delete(part);
            using (var file = new FileStream(part, options)) file.Write(Encoding.ASCII.GetBytes(_held().ToString(CultureInfo.InvariantCulture)));
            File.Move(part, path, overwrite: true);
        }
        // Its folder is gone, or takes no files. The next process counts as one of an ordinary program.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
