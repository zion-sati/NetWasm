// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IRuntimeFunctionAppender
{
    RuntimeFunctionAppendResult Append(
        IList<WasmFunctionDefinition> functions,
        int importCount,
        ImmutableArray<FilterFunclet> filters,
        IReadOnlyDictionary<int, int> filterIndices,
        MethodDefinitionModel? entryPoint,
        RuntimeInitializationPlan initialization,
        WasmEntryPointProfile entryPointProfile,
        bool runsFinalizers,
        JavaScriptAsyncMethodBinding? asyncBinding,
        IDictionary<string, int> asyncHelperIndices,
        IFunctionIndexResolver functionIndices,
        ICollection<ManagedBoundaryPlanEntry> boundaryEntries,
        EntityKey? entryPointArgumentFactory = null,
        ImmutableArray<EntityKey> startupPreflights = default,
        EntityKey? processExit = null);
}
