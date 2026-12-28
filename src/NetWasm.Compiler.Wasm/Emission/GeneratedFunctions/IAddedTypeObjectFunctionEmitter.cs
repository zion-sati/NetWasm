// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IAddedTypeObjectFunctionEmitter
{
    // The body of the function that registers the Type objects edits have added since the last full compile.
    byte[] Emit(ImmutableArray<TypeObjectRun> runs, RuntimeImportSelection imports);
}
