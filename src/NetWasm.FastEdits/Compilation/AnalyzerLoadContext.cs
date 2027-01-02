// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// The generators and analyzers of one folder, as the C# compiler keeps them apart: two packages may bring other versions of
/// one library. They share what the compiler has, but nothing that only this process has. All else is read into memory: a build may write or delete it while this
/// process runs.
/// </summary>
internal sealed class AnalyzerLoadContext(string folder, string compilerFolder, IAnalyzerFileFinder files) : AssemblyLoadContext("analyzers of " + folder)
{
    private static readonly string Runtime = RuntimeEnvironment.GetRuntimeDirectory();

    private readonly IAnalyzerFileFinder _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly ConcurrentDictionary<string, Lazy<Assembly>> _loaded = new(StringComparer.Ordinal);

    /// <summary>Whether it is one that this context found itself, and not one that other code loaded into it.</summary>
    public bool Has(Assembly assembly) => _loaded.Values.Any(loaded => loaded.IsValueCreated && loaded.Value == assembly);

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);
        if (OfTheCompiler(assemblyName) is { } shared) return shared;
        // Without the exception .NET would look among all that this process has.
        return LoadFile(_files.Find(assemblyName, folder) ?? throw new FileNotFoundException($"Could not load file or assembly '{assemblyName}'. The system cannot find the file specified.", assemblyName.FullName));
    }

    // Two threads may ask for one assembly at the same time, and the second load of it would fail.
    public Assembly LoadFile(string file) => _loaded.GetOrAdd(file, file => new(() =>
    {
        using var content = new MemoryStream(File.ReadAllBytes(file));
        return LoadFromStream(content);
    })).Value;

    private Assembly? OfTheCompiler(AssemblyName name)
    {
        if (!File.Exists(Path.Combine(Runtime, name.Name + ".dll")) && !File.Exists(Path.Combine(compilerFolder, name.Name + ".dll"))) return null;
        try
        {
            return Default.LoadFromAssemblyName(name);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
