// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IReturnedLaneFinder
{
    // The returned locals of the shape kept in its lanes, but for the captured ones, or null when none is.
    ReturnLanePlan? Find(StructuredMethod method, StructResultShape shape, IReadOnlyDictionary<int, LocalReferences> references,
        IReadOnlySet<int> captured);
}
