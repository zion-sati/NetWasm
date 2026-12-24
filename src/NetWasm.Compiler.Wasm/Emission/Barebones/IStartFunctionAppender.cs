// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal interface IStartFunctionAppender
{
    // Appends the function that runs the module initializers, and returns its index; null when there is none to run.
    int? Append(
        IList<WasmFunctionDefinition> functions,
        int importCount,
        IReadOnlyList<EntityKey> moduleInitializers,
        IReadOnlyDictionary<string, StaticInitializerGuard> guards);
}
