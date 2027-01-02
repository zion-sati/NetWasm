// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel.NativeLibraries;
using NetWasm.Compiler.Core.LibraryAllocations;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones module has no runtime for the native libraries to link into, so nwc links them into the module itself.
internal sealed class BarebonesLibraryLinker(
    IExportedFunctionNameReader exports,
    IAllocatorSelector allocators,
    INativeLibraryFunctionValidator functions,
    INativeLibraryLinker linker) : IBarebonesLibraryLinker
{
    private readonly IExportedFunctionNameReader _exports = exports ?? throw new ArgumentNullException(nameof(exports));
    private readonly IAllocatorSelector _allocators = allocators ?? throw new ArgumentNullException(nameof(allocators));
    private readonly INativeLibraryFunctionValidator _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly INativeLibraryLinker _linker = linker ?? throw new ArgumentNullException(nameof(linker));

    public byte[] Link(WasmModuleEmissionResult emitted, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(emitted);
        ArgumentNullException.ThrowIfNull(options);
        if (emitted.NativeImports.IsEmpty) return emitted.Module;
        var programFunctions = _exports.Read(emitted.Module);
        var archives = _allocators.Select(options.NativeArchives, programFunctions);
        var own = emitted.NativeImports.Where(import => import.LibraryName == AllocatorLibrary.Name && programFunctions.Contains(import.EntryPoint))
            .ToImmutableHashSet();
        var linked = emitted.NativeImports.Where(import => !own.Contains(import)).ToImmutableArray();
        _functions.Validate(linked, archives, options.Target);
        return _linker.Link(emitted.Module, new(
            [.. linked.Select(static import => import.EntryPoint).Distinct(StringComparer.Ordinal)],
            [.. archives.Select(static archive => archive.Path).Distinct(StringComparer.Ordinal)],
            emitted.StaticDataEnd,
            emitted.FunctionTableSize,
            options.Target,
            options.IntermediateOutputPath ?? Path.GetTempPath())
        {
            OwnFunctions = own.Select(static import => import.EntryPoint).ToImmutableHashSet(StringComparer.Ordinal),
        });
    }
}
