// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal static class LazyRootFramePlannerFactory
{
    public static ILazyRootFramePlanner Create(IRootClearElisionPlanner clears, IFallbackPublicationClassifier fallbacks) =>
        new LazyRootFramePlanner(
            new PublicationSiteReader(clears, fallbacks, new DeferredRootSelector()),
            new UnpublishedReturnFinder(),
            new PublicationReachReader(),
            new EntryLoopSelector(),
            new EnteredFrameAnalyzer());
}
