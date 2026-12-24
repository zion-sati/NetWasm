// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

// The paths through one if: the blocks of each arm, what runs on both, the regions around it and how its arms end.
internal sealed record TerminalBranchPaths(IReadOnlySet<StructuredBlockId> FirstArm,
    IReadOnlySet<StructuredBlockId> SecondArm, IReadOnlySet<StructuredBlockId> Common,
    ImmutableArray<StructuredRegion> Prefix, ImmutableArray<StructuredRegion> Tail,
    bool FirstLeaves, bool SecondLeaves, bool LeavesBeforeTail)
{
    // One arm always leaves the method, so what follows the if belongs to the other alone.
    public bool Early => FirstLeaves != SecondLeaves;
}
