// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

// .NET takes it from the files a process has in memory, and one that was started a moment ago has none yet.
internal sealed class LinuxProgramPathReader : IProgramPathReader
{
    // Added to the path of a program whose file was replaced or deleted while it runs.
    private const string Deleted = " (deleted)";

    public string Read(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        // One that ended and that its parent has not asked about yet has none, and neither has a part of the kernel.
        var path = new FileInfo($"/proc/{process.Id}/exe").LinkTarget ?? throw new InvalidOperationException("The process has no program.");
        return path.EndsWith(Deleted, StringComparison.Ordinal) ? path[..^Deleted.Length] : path;
    }
}
