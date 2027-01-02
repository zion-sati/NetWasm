// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class CompilerRuntimeLayoutBuilder(ICompilerRuntimeFeatureLister features) : ICompilerRuntimeLayoutBuilder
{
    private readonly ICompilerRuntimeFeatureLister _features = features ?? throw new ArgumentNullException(nameof(features));

    public CompilerRuntimeLayout Build(ManagedModuleCompilation compilation, string callbackObjectPath)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        ArgumentNullException.ThrowIfNull(callbackObjectPath);
        var layout = new CompilerRuntimeLayout(
            compilation.NativeCallbackSupport is null ? 3 : 4,
            compilation.Target,
            compilation.StaticDataEnd,
            compilation.EntryPoint,
            _features.List(compilation),
            compilation.NativeImports,
            compilation.InteropManifest.ImportModules);
        return compilation.NativeCallbackSupport is { } callbackSupport
            ? layout with
            {
                NativeCallbackSupport = new CompilerNativeCallbackSupport(
                    Path.GetFileName(callbackObjectPath),
                    callbackSupport.Sha256,
                    callbackSupport.Callbacks,
                    callbackSupport.TemporaryApplicationExports,
                    callbackSupport.TemporaryRuntimeExports,
                    callbackSupport.Trampolines,
                    callbackSupport.AskingTrampolines),
            }
            : layout;
    }
}
