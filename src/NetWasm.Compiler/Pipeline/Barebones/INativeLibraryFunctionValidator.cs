// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface INativeLibraryFunctionValidator
{
    // Fails when a library's archives do not define a function the program takes from it, with the type its declaration gives.
    void Validate(ImmutableArray<WasmNativeImport> functions, ImmutableArray<(string Library, string Path)> archives,
        WasmTarget target);
}
