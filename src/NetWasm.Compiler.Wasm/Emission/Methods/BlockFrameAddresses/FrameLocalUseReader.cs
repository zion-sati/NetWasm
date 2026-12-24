// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

internal sealed class FrameLocalUseReader : IFrameLocalUseReader
{
    public IEnumerable<int> Read(CilInstruction instruction, ValueFrameLayout layout)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(layout);
        if (instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress)
            return [CilOperandReader.GetIndex(instruction)];
        // A call stores a promoted local's lanes to its frame slot before it runs, and reloads them after it.
        return layout.AddressTakenAggregatePromotions.CallSynchronizations.TryGetValue(instruction.Offset, out var call)
            ? [.. call.LocalIndices, .. call.ReloadLocalIndices] : [];
    }
}
