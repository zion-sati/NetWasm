// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class SlotAccessCounter : ISlotAccessCounter
{
    public SlotAccesses Count(IReadOnlyList<CilInstruction> instructions)
    {
        var stores = new Dictionary<int, List<int>>();
        var loads = new Dictionary<int, int>();
        var addressed = new HashSet<int>();
        for (var index = 0; index < instructions.Count; index++)
        {
            switch (instructions[index])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }:
                    if (!stores.TryGetValue(local, out var list)) stores[local] = list = [];
                    list.Add(index);
                    break;
                case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }:
                    loads[local] = loads.GetValueOrDefault(local) + 1;
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    addressed.Add(local);
                    break;
            }
        }
        return new(stores, loads, addressed);
    }
}
