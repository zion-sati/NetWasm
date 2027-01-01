// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IReturnedCallFinder
{
    // The calls whose result the method returns as it is, by the offset of the ret. shape: what the method returns.
    ImmutableDictionary<int, int> Find(StructuredMethod method, StructResultShape shape);
}
