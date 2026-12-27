// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Cli;

internal sealed record ManagedModuleCompilation(
    byte[] CoreModule,
    int StaticDataEnd,
    HostInteropManifest InteropManifest,
    string Target,
    ManagedExecutableEntryPointAbi? EntryPoint = null,
    ImmutableArray<string> RuntimeFeatures = default,
    ImmutableArray<WasmFunctionImport> FunctionImports = default)
{
    public ImmutableArray<WasmNativeImport> NativeImports { get; init; } = [];
    public WasmNativeCallbackSupportArtifact? NativeCallbackSupport { get; init; }
    public SymbolSidecarArtifact? TypeSymbols { get; init; }
    public SymbolSidecarArtifact? MethodSymbols { get; init; }
    // Whether the compiled entry export completes before it returns. A world without the
    // Component Model's event loop (a plain core module) runs an asynchronous Main this way.
    public bool SynchronousEntry { get; init; } = true;
    // The lazily loaded pieces code splitting cut from the core module, by number (docs/code-splitting.md).
    public ImmutableArray<CodeSplittingPiece> Pieces { get; init; } = [];
    // What a program running the last hot-reload build needs to become this one, or null where it has to start again.
    public byte[]? Patch { get; init; }
    // What a program that starts from the module there is needs to become this one, or null where this module is needed whole.
    public HotReloadLoadPatch? LoadPatch { get; init; }
    // Why that program has to start again, or null where it need not or where there was no last build.
    public string? RestartReason { get; init; }
    // Which hot-reload build the core module is, and which one the patch applies to; null in any other build.
    public HotReloadBuild? HotReloadBuild { get; init; }
}
