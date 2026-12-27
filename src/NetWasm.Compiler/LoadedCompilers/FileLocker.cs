// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class FileLocker(IFileLockFactory locks, TimeProvider clock) : IFileLocker
{
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(20);

    private readonly IFileLockFactory _locks = locks ?? throw new ArgumentNullException(nameof(locks));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public IFileLock? Lock(string path, TimeSpan limit)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var start = _clock.GetTimestamp();
        while (true)
        {
            if (_locks.Create(path) is { } taken)
            {
                if (taken.Holds()) return taken;
                // Deleted since it was opened, it locks nothing.
                taken.Dispose();
            }
            if (_clock.GetElapsedTime(start) >= limit) return null;
            Thread.Sleep(Look);
        }
    }
}
