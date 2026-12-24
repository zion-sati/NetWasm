// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

internal interface IEntryLoopSelector
{
    // The loops that enter the frame before they begin.
    List<StructuredLoopRegion> Select(StructuredMethod method, HashSet<int> publishingOffsets);
}
