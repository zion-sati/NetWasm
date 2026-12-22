// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class CompilerMetadataSidecarBuilder(ICompilerRuntimeFeatureLister features) : ICompilerMetadataSidecarBuilder
{
    private readonly ICompilerRuntimeFeatureLister _features = features ?? throw new ArgumentNullException(nameof(features));

    public CompilerMetadataSidecar Build(ManagedModuleCompilation compilation)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        var functionImports = compilation.FunctionImports.IsDefault ? [] : compilation.FunctionImports;
        return new(
            1,
            compilation.Target,
            _features.List(compilation),
            [.. functionImports.Select(import => new CompilerFunctionImportSidecar(
                import.Module,
                import.Name,
                import.Type.Parameters,
                import.Type.Result))]);
    }
}
