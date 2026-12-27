// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Compilation;

/// <summary>Loads the generators and analyzers that the build named, with one context for each of their folders.</summary>
/// <param name="compilerFolder">Where the build's C# compiler is. This process has the same one, and more.</param>
/// <param name="files">The files that the build named.</param>
internal sealed class AnalyzerAssemblyLoader(string compilerFolder, IAnalyzerFileFinder files) : IAnalyzerAssemblyLoader
{
    private readonly IAnalyzerFileFinder _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly ConcurrentDictionary<string, AnalyzerLoadContext> _contexts = new(StringComparer.Ordinal);

    // Known since it was made.
    public void AddDependencyLocation(string fullPath)
    {
    }

    public Assembly LoadFromPath(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);
        return _contexts.GetOrAdd(Path.GetDirectoryName(fullPath)!, folder => new(folder, compilerFolder, _files)).LoadFromAssemblyName(AssemblyName.GetAssemblyName(fullPath));
    }
}
