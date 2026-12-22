// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

internal interface IUnpublishedReturnFinder
{
    // Whether some path from the method's entry to a return publishes nothing.
    bool Find(StructuredMethod method, HashSet<StructuredBlockId> publishing);
}
