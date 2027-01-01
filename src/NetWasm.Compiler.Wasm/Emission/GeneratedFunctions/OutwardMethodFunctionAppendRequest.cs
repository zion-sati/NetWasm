// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed record OutwardMethodFunctionAppendRequest(
    IList<WasmFunctionDefinition> Functions,
    int ImportCount,
    IDictionary<string, int> AsyncHelperIndices,
    string GeneratedFunctionName,
    string ExportName,
    MethodDefinitionModel Method,
    JavaScriptAsyncMethodBinding? AsyncBinding,
    ManagedAsyncBoundaryNames? AsyncNames,
    ManagedAsyncBoundaryKinds? AsyncKinds,
    RuntimeInitializationPlan Initialization,
    bool HasFinalizers,
    bool ReportTerminalExceptions,
    ManagedBoundaryKind SynchronousKind,
    IFunctionIndexResolver FunctionIndices,
    ICollection<ManagedBoundaryPlanEntry> BoundaryEntries,
    EntityKey? ArgumentFactory = null,
    InteropImportPlan? InteropImports = null,
    MethodInstanceModel? EntryCompletion = null,
    ImmutableArray<EntityKey> StartupPreflights = default,
    EntityKey? ProcessExit = null,
    bool InitializesRuntime = true,
    // The method does nothing, so its entry has nothing to ready the runtime for and leaves nothing to finalize.
    bool MethodDoesNothing = false);
