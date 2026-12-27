// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// The generators and analyzers of one folder, as the C# compiler keeps them apart: two packages may bring other versions of
/// one library. They share what the compiler has. All else is read into memory: a build may write or delete it while this
/// process runs.
/// </summary>
internal sealed class AnalyzerLoadContext(string folder, IAnalyzerFileFinder files) : AssemblyLoadContext("analyzers of " + folder)
{
    private readonly IAnalyzerFileFinder _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly ConcurrentDictionary<string, Lazy<Assembly>> _loaded = new(StringComparer.Ordinal);

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);
        return OfTheCompiler(assemblyName) ?? (_files.Find(assemblyName, folder) is { } file ? LoadOnce(file) : null);
    }

    // Two threads may ask for one assembly at the same time, and the second load of it would fail.
    private Assembly LoadOnce(string file) => _loaded.GetOrAdd(file, file => new(() =>
    {
        using var content = new MemoryStream(File.ReadAllBytes(file));
        return LoadFromStream(content);
    })).Value;

    private static Assembly? OfTheCompiler(AssemblyName name)
    {
        try
        {
            return Default.LoadFromAssemblyName(name);
        }
        catch (Exception exception) when (exception is IOException or BadImageFormatException)
        {
            return null;
        }
    }
}
