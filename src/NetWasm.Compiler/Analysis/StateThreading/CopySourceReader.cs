// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A store of what a local holds, as it is.
internal sealed class CopySourceReader(ISlotAccessReader slots) : IStoredSourceReader
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public int? Read(ImmutableArray<CilInstruction> instructions, int store) =>
        _slots.Read(instructions[store - 1]) is { Slot: (false, var source), Kind: SlotAccessKind.Load } ? source : null;
}
