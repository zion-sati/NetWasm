// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Threading;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// Work on a file that is tried again when it is refused. Windows refuses a file for a moment while another process deletes or
/// replaces it, or a virus scanner reads it. Elsewhere a refusal is final.
/// </summary>
internal sealed class FileAttempts(int times, TimeSpan pause) : IFileAttempts
{
    public static FileAttempts OfThisSystem { get; } = new(OperatingSystem.IsWindows() ? 10 : 1, TimeSpan.FromMilliseconds(100));

    public bool Try(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        for (var time = 1; ; time++)
        {
            try
            {
                work();
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (time >= times) return false;
                Thread.Sleep(pause);
            }
        }
    }
}
