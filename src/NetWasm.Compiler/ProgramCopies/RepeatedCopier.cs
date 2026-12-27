// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace NetWasm.Compiler.ProgramCopies;

/// <summary>
/// Copies again while a file can't be read or written. On Windows a file is in use while another build renames it to its place or a
/// virus scanner reads it. Each time looks at what is there by then, so a copy that differs is not waited for.
/// </summary>
internal sealed class RepeatedCopier(ICheckedCopier copier, TimeSpan pause) : ICheckedCopier
{
    internal const int Times = 10;

    private readonly ICheckedCopier _copier = copier ?? throw new ArgumentNullException(nameof(copier));

    public IDisposable? Copy(IReadOnlyList<CopiedFile> files, string folder)
    {
        for (var time = 1; ; time++)
        {
            try
            {
                return _copier.Copy(files, folder);
            }
            catch (Exception exception) when (time < Times && exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(pause);
            }
        }
    }
}
