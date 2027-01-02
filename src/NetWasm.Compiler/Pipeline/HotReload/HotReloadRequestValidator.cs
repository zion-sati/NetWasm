// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class HotReloadRequestValidator : IHotReloadRequestValidator
{
    public void Validate(MetadataCompilationSnapshot metadata, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(options);
        if (options.Optimization != FinalWasmOptimization.O0)
            throw Refused($"hot reload works only at optimization level O0; this build asks for {options.Optimization}");
        if (options.CodeSplitting)
            throw Refused("hot reload and code splitting cannot be on in one build");
        if (options.Barebones)
            throw Refused("a barebones module has no hot reload");
        var assemblies = metadata.Assemblies.Select(static assembly => assembly.Identity.Name).ToHashSet(StringComparer.Ordinal);
        var unknown = options.HotReloadAssemblies.Where(name => !assemblies.Contains(name)).Order(StringComparer.Ordinal).ToArray();
        if (unknown.Length != 0)
            throw Refused($"hot reload names assemblies the program does not have: {string.Join(", ", unknown)}");
    }

    private static CompilerException Refused(string message) => new(new CompilerDiagnostic(DiagnosticCode.HotReload, message));
}
