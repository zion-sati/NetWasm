// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>Finds the socket file that .NET makes for a pipe, everywhere but on Windows.</summary>
internal sealed class PipeFileLocator : IPipeFileLocator
{
    // What .NET puts before the pipe's name.
    private const string Prefix = "CoreFxPipe_";

    public string? Locate(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return OperatingSystem.IsWindows() ? null : Path.Combine(Path.GetTempPath(), Prefix + name);
    }
}
