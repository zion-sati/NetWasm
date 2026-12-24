// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class RootFrameEntryEmitter(ILazyRootFrameEmitter lazyRootFrames) : IRootFrameEntryEmitter
{
    private readonly ILazyRootFrameEmitter _lazyRootFrames = lazyRootFrames ??
        throw new ArgumentNullException(nameof(lazyRootFrames));

    public RootFrameEntry Emit(IWasmInstructionWriter code, RootPublicationSite site, StoredRootSlots stored)
    {
        if (site.Context.LazyRootFrame is not { } lazy || lazy.Entered.Contains(site.Offset))
        {
            return RootFrameEntry.Unguarded;
        }
        if (stored.PublishesLiveRoot)
        {
            // The slots stored are written before anything can collect, so the entry need not zero them.
            _lazyRootFrames.Emit(code, LazyRootFrameStep.Ensure, site.Context, publishedSlots: stored.Slots);
            return RootFrameEntry.Unguarded;
        }
        if (stored.Slots.Count == 0)
        {
            return RootFrameEntry.NothingToPublish;
        }
        _lazyRootFrames.Emit(code, LazyRootFrameStep.Test, site.Context);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        return RootFrameEntry.Guarded;
    }
}
