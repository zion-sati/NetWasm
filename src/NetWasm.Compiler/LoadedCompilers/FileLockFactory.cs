// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class FileLockFactory : IFileLockFactory
{
    // A time in these ten years, at random, is one that no other file has. All of them are past, so nothing is built for it.
    private static readonly DateTime First = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly long Range = TimeSpan.FromDays(3650).Ticks;

    public IFileLock? Create(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (Open(path) is not { } file) return null;
        var written = First.AddTicks(Random.Shared.NextInt64(Range));
        try
        {
            File.SetLastWriteTimeUtc(file.SafeFileHandle, written);
        }
        catch
        {
            file.Dispose();
            throw;
        }
        return new FileLock(path, file, written);
    }

    private static FileStream? Open(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            return new(path, options);
        }
        // Another process has it, or on Windows deletes it at this moment, which is a refusal there. Elsewhere a refusal is one for good,
        // as of another user's file. Without its folder there is nothing to wait for either.
        catch (Exception exception) when (exception is IOException and not DirectoryNotFoundException ||
            (exception is UnauthorizedAccessException && OperatingSystem.IsWindows()))
        {
            return null;
        }
    }
}
