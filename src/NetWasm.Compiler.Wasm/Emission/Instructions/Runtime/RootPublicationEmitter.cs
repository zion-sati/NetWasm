// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class RootPublicationEmitter(
    IRootSlotBinder binder,
    IFilterEnvironmentRootEmitter filterEnvironmentRoots,
    IStoredRootSlotSelector selector,
    IRootFrameEntryEmitter frames,
    IRootSlotStoreEmitter stores) : IRootPublicationEmitter
{
    private readonly IRootSlotBinder _binder = binder ?? throw new ArgumentNullException(nameof(binder));
    private readonly IFilterEnvironmentRootEmitter _filterEnvironmentRoots = filterEnvironmentRoots ??
        throw new ArgumentNullException(nameof(filterEnvironmentRoots));
    private readonly IStoredRootSlotSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly IRootFrameEntryEmitter _frames = frames ?? throw new ArgumentNullException(nameof(frames));
    private readonly IRootSlotStoreEmitter _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, bool constructorCall = false)
    {
        var context = request.Context;
        var offset = request.Instruction.Offset;
        if (!context.RootMap.Safepoints.TryGetValue(offset, out var safepoint))
        {
            return;
        }
        var roots = constructorCall
            ? safepoint.ConstructorCallRoots
            : safepoint.Roots;
        if (context.RootMap.SlotCount == 0 && roots.IsEmpty)
        {
            return;
        }
        if (constructorCall && roots.IsEmpty)
        {
            _filterEnvironmentRoots.Emit(code, context);
            return;
        }

        var bySlot = _binder.Bind(context.RootMap, roots);
        _filterEnvironmentRoots.Emit(code, context);
        var site = new RootPublicationSite(context, offset, safepoint, constructorCall, roots, bySlot);
        var stored = _selector.Select(site);
        var entry = _frames.Emit(code, site, stored);
        if (entry == RootFrameEntry.NothingToPublish)
        {
            return;
        }
        for (var slot = 0; slot < bySlot.Length; slot++)
        {
            if (stored.Slots.Contains(slot)) _stores.Emit(request, code, slot, bySlot[slot]);
        }
        if (entry == RootFrameEntry.Guarded) code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
