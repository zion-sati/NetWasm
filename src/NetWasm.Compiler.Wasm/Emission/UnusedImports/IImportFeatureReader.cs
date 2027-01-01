// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

internal interface IImportFeatureReader
{
    // For each import, the runtime feature it belongs to, or null where every program's runtime has it.
    ImmutableArray<string?> Read(ImmutableArray<WasmFunctionImport> imports);
}
