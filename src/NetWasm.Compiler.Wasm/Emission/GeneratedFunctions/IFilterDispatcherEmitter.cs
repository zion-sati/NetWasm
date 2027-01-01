// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IFilterDispatcherEmitter
{
    // Earlier is the function that answers for the filters that the running program has besides these; null where there are none.
    byte[] Emit(
        ImmutableArray<FilterFunclet> filters,
        IReadOnlyDictionary<int, int> functionIndices,
        int? earlier);
}
