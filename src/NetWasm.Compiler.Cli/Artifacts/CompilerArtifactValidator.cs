// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using NetWasm.Compiler.Wasm.Emission.NativeInterop;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class CompilerArtifactValidator(INativeCallbackSupportArtifactValidator callbackSupport) : ICompilerArtifactValidator
{
    private readonly INativeCallbackSupportArtifactValidator _callbackSupport =
        callbackSupport ?? throw new ArgumentNullException(nameof(callbackSupport));

    public void Validate(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var compilation = request.Compilation;
        if (compilation.NativeImports.IsDefault)
        {
            throw new InvalidOperationException("The compiler native import facts are uninitialized.");
        }
        _callbackSupport.Validate(compilation.NativeCallbackSupport);
        if (compilation.NativeCallbackSupport is not null && request.RuntimeLayoutPath is null)
        {
            throw CliOptionException.Create("native callbacks require -runtimelayout");
        }
        ValidateDistinctPaths(request);
    }

    // Outputs may be copied between case-sensitive and case-insensitive hosts,
    // so no two may differ only by case.
    private static void ValidateDistinctPaths(CompilerArtifactWriteRequest request)
    {
        var distinct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in new[]
                 {
                     request.CoreModulePath,
                     request.CallbackObjectPath,
                     request.RuntimeLayoutPath,
                     request.InteropManifestPath,
                     request.CompilerMetadataPath,
                     request.TypeSymbolsPath,
                     request.MethodSymbolsPath,
                 })
        {
            if (path is not null && !distinct.Add(Path.GetFullPath(path)))
            {
                throw CliOptionException.Create("compiler output and sidecar paths must be distinct");
            }
        }
    }
}
