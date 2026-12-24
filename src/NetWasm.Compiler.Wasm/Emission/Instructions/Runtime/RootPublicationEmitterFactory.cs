// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal static class RootPublicationEmitterFactory
{
    public static RootPublicationEmitter Create(
        ITargetLayout layouts,
        IFilterEnvironmentRootEmitter filterEnvironmentRoots,
        IValueFrameAddressEmitter addresses,
        IStackStorageAnchorValueEmitter anchors,
        ILazyRootFrameEmitter lazyRootFrames)
    {
        var lanes = new PromotedRootLaneFinder(new CallArgumentLaneFinder());
        var sources = new RootSourceValueEmitter(layouts, addresses, anchors, new RootSourceLocalFinder(layouts));
        return new(
            new RootSlotBinder(),
            filterEnvironmentRoots,
            new StoredRootSlotSelector(new DeferredRootSelector()),
            new RootFrameEntryEmitter(lazyRootFrames),
            new RootSlotStoreEmitter(layouts, new RootValueEmitter(layouts, lanes, sources)));
    }
}
