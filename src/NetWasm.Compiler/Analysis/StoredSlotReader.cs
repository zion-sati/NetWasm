// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

internal sealed class StoredSlotReader(ISlotAccessReader accesses) : IStoredSlotReader
{
    private readonly ISlotAccessReader _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));

    public Slot? Read(CilInstruction instruction) =>
        _accesses.Read(instruction) is { Kind: SlotAccessKind.Store } access ? access.Slot : null;
}
