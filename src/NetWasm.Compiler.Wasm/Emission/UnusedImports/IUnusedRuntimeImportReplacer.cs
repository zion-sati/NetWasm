// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

internal interface IUnusedRuntimeImportReplacer
{
    // The functions are finished: a call added later could name an import this replaced.
    UsedRuntimeImports Replace(
        ImmutableArray<WasmFunctionImport> imports,
        IReadOnlyList<WasmFunctionDefinition> functions,
        IReadOnlyCollection<WasmExport> exports);
}
