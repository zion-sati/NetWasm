// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

internal static class LoopTargets
{
    internal static LoopExitTargetFinder Exits() => new(new CatchContinuationFinder(), new EnteredProtectedBlockFinder());

    internal static LoopLeaveTargetFinder Leaves() => new(new CatchContinuationFinder(), new EnteredProtectedBlockFinder());

    internal static GoingOnExitJoinFinder GoingOn() => new(new SelfContainedWayFinder(), ExitJoinGraphs.Finder());
}
