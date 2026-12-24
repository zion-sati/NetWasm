// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class CompilerSymbolSidecarSelector : ICompilerSymbolSidecarSelector
{
    public CompilerSymbolSidecars Select(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var compilation = request.Compilation;
        var type = request.TypeSymbolsPath is null
            ? null
            : new CompilerSymbolSidecar(
                request.TypeSymbolsPath,
                compilation.TypeSymbols ?? throw new InvalidOperationException(
                    "the compile did not produce its type-symbols sidecar"));
        var method = request.MethodSymbolsPath is null
            ? null
            : new CompilerSymbolSidecar(
                request.MethodSymbolsPath,
                compilation.MethodSymbols ?? throw new InvalidOperationException(
                    "stack-trace instrumentation did not produce its method-symbols sidecar"));
        return new(type, method);
    }
}
