// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayAccessOriginCollector
{
    // The slot whose array each array access reads, by the access's offset, among the candidate slots.
    Dictionary<int, ArrayReferenceSlot> Collect(StructuredMethod method, HashSet<ArrayReferenceSlot> candidates);
}
