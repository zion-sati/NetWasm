// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public sealed class ExactSlotTransfer(IPushedSlotReader pushes) : IExactSlotTransfer
{
    private readonly IPushedSlotReader _pushes = pushes ?? throw new ArgumentNullException(nameof(pushes));

    public void Transfer(
        CilInstruction instruction,
        List<StackSlot> slots,
        int after,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> soleElements)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(argumentType);
        ArgumentNullException.ThrowIfNull(soleElements);
        if (instruction.Operation == CilOperation.Duplicate && slots.Count != 0)
        {
            slots.Add(slots[^1]);
            return;
        }
        // An instruction leaves the slots below what it pops untouched: an
        // array initializer's stelem.ref leaves the array its dup copied. One
        // whose stack effect is not known (a call) pushes at most one value, so
        // the slots below the next stack's top are ones it left untouched.
        var kept = (CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction)) is { } effect && effect.Pops <= slots.Count &&
            slots.Count - effect.Pops + effect.Pushes == after
                ? slots.Count - effect.Pops
                : Math.Min(slots.Count, Math.Max(after - 1, 0));
        var pushed = after > kept ? _pushes.Read(instruction, slots, localSignatureTypes, argumentType, soleElements) : default;
        slots.RemoveRange(kept, slots.Count - kept);
        while (slots.Count < after)
        {
            slots.Add(slots.Count == after - 1 ? pushed : default);
        }
    }
}
