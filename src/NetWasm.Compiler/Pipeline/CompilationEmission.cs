// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationEmission(
    WasmMethodLoweringResult lowering,
    RuntimeTypeSymbolTable typeSymbols,
    bool readsTypeNames,
    PlacedModule placement,
    ProgramNumbers numbers,
    IRuntimeIntrinsicRegistry intrinsics)
{
    // The module in its place, of a program that starts by itself or of a running one with an edit in it.
    public PlacedModule Placement { get; } = placement ?? throw new ArgumentNullException(nameof(placement));

    public WasmModuleEmissionResult Result => Placement.Emission;

    // The numbers a hot-reload build's program knows its parts by; none in another build.
    public ProgramNumbers Numbers { get; } = numbers ?? throw new ArgumentNullException(nameof(numbers));

    // The methods the compiler writes itself where they are called.
    public IRuntimeIntrinsicRegistry Intrinsics { get; } = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public WasmMethodLoweringResult Lowering { get; } = lowering ??
        throw new ArgumentNullException(nameof(lowering));

    // Every runtime type's names, which the type-symbols sidecar takes.
    public RuntimeTypeSymbolTable TypeSymbols { get; } = typeSymbols ??
        throw new ArgumentNullException(nameof(typeSymbols));

    // Built with type names and reaching CoreLib's type-symbols loader, which only name readers call: the sidecar
    // then names every type whose name the program can read, and the program loads it.
    public bool ReadsTypeNames { get; } = readsTypeNames;
}
