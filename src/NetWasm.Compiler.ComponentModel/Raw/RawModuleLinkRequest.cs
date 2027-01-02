// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Debugging;

public sealed record RawModuleLinkRequest(
    string ApplicationModulePath,
    string RuntimeModulePath,
    string OutputPath,
    ComponentTarget Target,
    FinalWasmOptimization Optimization = FinalWasmOptimization.Oz)
{
    public WasmOptimizationOverrides? OptimizationOverrides { get; init; }
    public ImmutableArray<WasmInternalExport> InternalRuntimeExports { get; init; } = [];
    public ImmutableArray<WasmInternalExport> InternalApplicationExports { get; init; } = [];

    // Debug information (NetWasmDebugInfo): the module's names, and DWARF lines with the program's method symbols.
    public WasmDebugInformation? DebugInformation { get; init; }

    // For a module that gets a JavaScript host of its own: what the host is written from. The module then has its id.
    public ModuleHostInterface? HostInterface { get; init; }

    // Code splitting (NetWasmCodeSplitting): the lazily loaded pieces nwc cut from the application module. Each is
    // optimized as the linked module is and written to its output path; a piece imports what it uses from the linked
    // module by name, so it does not take part in the merge (docs/code-splitting.md).
    public ImmutableArray<RawModuleLinkPiece> Pieces { get; init; } = [];
}

/// <summary>A lazily loaded piece of the application module and where its optimized module goes.</summary>
public sealed record RawModuleLinkPiece(string ModulePath, string OutputPath);
