// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.TryReentries;

namespace NetWasm.Compiler.Metadata;

internal static class CilTryReentryLowererFactory
{
    public static ICilTryReentryLowerer Create()
    {
        var transfers = new TryTransferTargetResolver();
        return new CilTryReentryLowerer(
            new TryReentryFinder(new ExceptionZoneNestingBuilder(), new EnteredZoneFinder()),
            new EnteredTryFinder(),
            new TryEntryPlanner(),
            new TryEntryPlacer(),
            new ReenteredInstructionWriter(
                new TryEntryPointBuilder(transfers),
                new ReentryLeaveBuilder(),
                new CopiedInstructionRetargeter(transfers)),
            new ReenteredRegionRemapper());
    }
}
