// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class EndReasonWriter : IEndReasonWriter
{
    public void Write(string notePath, string reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        ArgumentException.ThrowIfNullOrEmpty(reason);
        var path = EndReasonPath.Of(notePath);
        var part = $"{path}.{Guid.NewGuid():N}";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            using (var file = new StreamWriter(part, options)) file.Write(reason);
            try
            {
                File.Move(part, path);
            }
            finally
            {
                File.Delete(part);
            }
        }
        // There is one already, or its folder is gone or takes no files.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
