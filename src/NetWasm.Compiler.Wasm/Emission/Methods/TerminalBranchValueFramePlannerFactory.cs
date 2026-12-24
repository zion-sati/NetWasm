// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal static class TerminalBranchValueFramePlannerFactory
{
    public static TerminalBranchValueFramePlanner Create(IArgumentSignatureTypeResolver argumentTypes)
    {
        var collector = new StructuredRegionBlockCollector();
        return new(new FrameMoveEligibilityDecider(argumentTypes), collector, new FrameUseFinder(), new RootedSafepointFinder(),
            new TerminalBranchPlacer(
                new TerminalBranchPathReader(collector, new RegionLeaveDecider(), new StraightTailDecider()),
                new FramedSideSelector(new UnframedRootDecider()),
                new TerminalFramePlanAssembler()));
    }
}
