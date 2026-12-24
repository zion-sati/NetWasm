// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

// An exported asynchronous method. A process entry point's arguments come from ArgumentFactory; at a JavaScript boundary
// InteropImports holds what converts the parameters, and without it they are passed through.
internal sealed record AsyncExport(
    MethodDefinitionModel Method,
    JavaScriptAsyncMethodBinding Binding,
    RuntimeImportSelection RuntimeImports,
    EntityKey? ArgumentFactory,
    InteropImportPlan? InteropImports);
