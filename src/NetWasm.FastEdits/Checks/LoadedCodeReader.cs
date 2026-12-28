// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Checks;

/// <param name="program">The program that this process runs, which every list of its modules has.</param>
internal sealed class LoadedCodeReader(INativeModuleReader modules, IArtifactPathResolver paths, string program) : ILoadedCodeReader
{
    private readonly INativeModuleReader _modules = modules ?? throw new ArgumentNullException(nameof(modules));
    private readonly IArtifactPathResolver _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly string _program = program ?? throw new ArgumentNullException(nameof(program));

    public LoadedCode Read()
    {
        // One that code made while it ran has nothing of a file, and translated texts are no code.
        var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(static assembly => !assembly.IsDynamic && string.IsNullOrEmpty(assembly.GetName().CultureName)).ToLookup(static assembly => assembly.Location.Length > 0);
        return new(
            [.. assemblies[true].Select(static assembly => assembly.Location)],
            [.. assemblies[false].Where(static assembly => !IsOwn(assembly)).Select(static assembly => assembly.ToString())],
            ReadModules());
    }

    private ImmutableArray<string> ReadModules()
    {
        // Not all that has code is a file. The libraries of macOS itself are in a cache that its loader shares between all processes, and
        // have no file of their own.
        ImmutableArray<string> files = [.. _modules.Read().Where(File.Exists)];
        // Without the list nobody would notice a library.
        var program = _paths.Resolve(_program);
        return files.Any(file => _paths.Resolve(file) == program) ? files : throw new NoFastEditsException("The system does not say which libraries the process of the C# compiler has loaded.");
    }

    // A name proves nothing: any code can load an assembly from bytes, also into a context that is not its own.
    private static bool IsOwn(Assembly assembly) => AssemblyLoadContext.GetLoadContext(assembly) is AnalyzerLoadContext context && context.Has(assembly);
}
