// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel.NativeLibraries;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones module has no runtime for the native libraries to link into, so nwc links them into the module itself.
internal sealed class BarebonesLibraryLinker(INativeLibraryFunctionValidator functions, INativeLibraryLinker linker) :
    IBarebonesLibraryLinker
{
    private readonly INativeLibraryFunctionValidator _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly INativeLibraryLinker _linker = linker ?? throw new ArgumentNullException(nameof(linker));

    public byte[] Link(WasmModuleEmissionResult emitted, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(emitted);
        ArgumentNullException.ThrowIfNull(options);
        if (emitted.NativeImports.IsEmpty) return emitted.Module;
        _functions.Validate(emitted.NativeImports, options.NativeArchives, options.Target);
        return _linker.Link(emitted.Module, new(
            [.. emitted.NativeImports.Select(static import => import.EntryPoint).Distinct(StringComparer.Ordinal)],
            [.. options.NativeArchives.Select(static archive => archive.Path).Distinct(StringComparer.Ordinal)],
            emitted.StaticDataEnd,
            emitted.FunctionTableSize,
            options.Target,
            options.IntermediateOutputPath ?? Path.GetTempPath()));
    }
}
