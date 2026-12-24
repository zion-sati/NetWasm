// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.LeaveChains;

namespace NetWasm.Compiler.Metadata;

internal static class CilLeaveChainerFactory
{
    public static ICilLeaveChainer Create() =>
        new CilLeaveChainer(
            new LeaveChainPlanner(
                new ExceptionScopeFinder(),
                new InnermostScopeFinder(),
                new MultiScopeLeaveFinder(),
                new PassedTargetFinder(),
                new LaterGroupLeaveFilter(new GroupEndFinder()),
                new ChainHopSelector()),
            new ChainedLeaveBodyAssembler(
                new AddedLeavePlacer(),
                new ChainedInstructionWriter(),
                new ChainedRegionRemapper()));
}
