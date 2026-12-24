// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface IStraightTailDecider
{
    // Whether the regions are a tail each arm can carry.
    bool Decide(StructuredMethod method, ImmutableArray<StructuredRegion> tail);
}
