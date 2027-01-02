// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Reflection;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Rewriting;

/// <summary>
/// Loads a task by its file, as MSBuild does. The C# compiler looks for its analyzers by name instead. Avalonia.Build.Tasks.dll
/// has another name in itself in each version.
/// </summary>
/// <param name="buildFolder">Where MSBuild is.</param>
internal sealed class TaskLoader(string buildFolder) : ITaskLoader
{
    public Assembly Load(string file)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        return new AnalyzerLoadContext(Path.GetDirectoryName(file)!, buildFolder, new AnalyzerFileFinder([file])).LoadFile(file);
    }
}
