// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ICallResultStoreFinder
{
    // The calls whose results the next instruction stores whole, by the store's offset. ownedStores: stores another plan
    // emits; unframedLocals: locals without a frame slot a whole stloc writes, besides those of no value type.
    ImmutableDictionary<int, (int Call, StructResultShape Shape)> Find(StructuredMethod method, IReadOnlySet<int> ownedStores,
        IReadOnlySet<int> unframedLocals);
}
