// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal sealed class OriginTransfer(IStackEffectResolver stackEffects, ICalledMethodResolver calledMethods) : IOriginTransfer
{
    private readonly IStackEffectResolver _stackEffects = stackEffects ?? throw new ArgumentNullException(nameof(stackEffects));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public void Apply(CilInstruction instruction, BlockOrigins state, ReceiverSlotUses slots, IDictionary<Slot, int> constructedStores)
    {
        var origins = state.Stack;
        if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
        {
            // An instruction this does not follow ends what the tracked stack can say.
            origins.Clear();
            return;
        }
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                var loaded = SlotInstructions.Loaded(instruction);
                origins.Add(state.Stored.TryGetValue(loaded, out var held)
                    ? held
                    : loaded == new Slot(true, 0) ? ReceiverOrigin.This : new ReceiverOrigin(ReceiverOriginKind.Loaded, loaded, state.Block));
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                var slot = SlotInstructions.Stored(instruction)!.Value;
                var value = origins[^1];
                origins.RemoveAt(origins.Count - 1);
                // A slot exposed by address can change without a store instruction. A
                // proven this stored to a local, as inlining a chained constructor
                // spills it, is as good as a constructed object.
                var constructed = (value.Kind == ReceiverOriginKind.Constructed || value.Kind == ReceiverOriginKind.This && slots.ThisHolds) &&
                    !slots.Exposed.Contains(slot);
                state.Stored[slot] = constructed ? ReceiverOrigin.Constructed : ReceiverOrigin.Unknown;
                if (constructed && slots.StoreCounts[slot] == 1) constructedStores[slot] = state.Block;
                // A value loaded from the slot before the store still holds the old one.
                for (var index = 0; index < origins.Count; index++)
                {
                    if (origins[index] is { Kind: ReceiverOriginKind.Loaded or ReceiverOriginKind.This } old && old.Slot == slot)
                    {
                        origins[index] = ReceiverOrigin.Unknown;
                    }
                }
                return;
            case CilOperation.Duplicate:
                origins.Add(origins[^1]);
                return;
        }
        origins.RemoveRange(origins.Count - pops, pops);
        for (var push = 0; push < pushes; push++)
        {
            origins.Add(instruction.Operation == CilOperation.NewObject &&
                _calledMethods.Resolve(instruction) is { DeclaringType.IsValueType: false }
                ? ReceiverOrigin.Constructed
                : ReceiverOrigin.Unknown);
        }
    }
}
