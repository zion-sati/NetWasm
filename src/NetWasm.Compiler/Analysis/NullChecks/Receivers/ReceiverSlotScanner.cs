// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal sealed class ReceiverSlotScanner(IAddressTakenVariableFinder addressTaken) : IReceiverSlotScanner
{
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public ReceiverSlotUses Scan(CilMethodBody body, bool thisIsNonNull)
    {
        var exposed = _addressTaken.Find(body.Instructions);
        var stores = body.Instructions.Select(SlotInstructions.Stored).OfType<Slot>().GroupBy(static slot => slot)
            .ToDictionary(static group => group.Key, static group => group.Count());
        var thisSlot = new Slot(true, 0);
        return new ReceiverSlotUses(exposed, stores, thisIsNonNull && !exposed.Contains(thisSlot) && !stores.ContainsKey(thisSlot));
    }
}
