// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

internal sealed class RegionTerminalFinder : IRegionTerminalFinder
{
    public ImmutableHashSet<int> Find(ControlFlowStructuringState state) =>
        [.. state.LoopContinueTargets.Take(1), .. state.LoopExitTargets.Take(1)];
}
