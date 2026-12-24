// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface ICallResultLaneFinder
{
    // The calls whose results stay in lanes, each stored into a local, none of the captured ones, that only field reads use.
    CallResultLanePlan Find(StructuredMethod method, IReadOnlyDictionary<int, LocalReferences> references, IReadOnlySet<int> captured);
}
