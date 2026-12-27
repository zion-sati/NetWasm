// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>For Windows: there the loaded compiler goes to the project's path for each request (<see cref="AwayListener"/>).</summary>
internal sealed class ProjectPathChecker : IProjectFolderChecker
{
    public bool Check(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        return Directory.Exists(folder);
    }
}
