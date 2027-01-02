// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IRepeatedArrayStoreFinder
{
    // The accessed slots that repeated code stores without a loop inside it that reads the same of the array on every turn.
    IReadOnlySet<ArrayReferenceSlot> Find(
        StructuredMethod method, IReadOnlyDictionary<int, ArrayReferenceSlot> accesses, IReadOnlySet<ArrayReferenceSlot> grids);
}
