// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IExceptionGetterFinder
{
    // Each reachable getter of CoreLib's RuntimeExceptionHelpers among the emitted methods, as its function index by
    // the tag of the exception kind it returns.
    IReadOnlyDictionary<int, int> Find(
        ImmutableArray<ManagedDefinitionEmission> methods,
        IFunctionIndexResolver functionIndices);
}
