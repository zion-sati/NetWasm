// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal interface IArgumentLaneFinder
{
    // The struct temporaries, none of the captured locals, built only to be passed whole to a call that takes them by fields.
    ArgumentLanePlan Find(StructuredMethod method, IReadOnlyDictionary<int, LocalReferences> references, IReadOnlySet<int> captured);
}
