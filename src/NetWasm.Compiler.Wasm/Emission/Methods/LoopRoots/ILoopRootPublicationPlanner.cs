// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

internal interface ILoopRootPublicationPlanner
{
    // The loops that write root slots before they begin. Asked once the frame's entry (LazyRootFrame) and the value
    // elisions are planned; the elisions are planned again where the answer is not empty.
    ImmutableArray<LoopRootPublication> Plan(StructuredMethod method, MethodEmissionContext context);
}
