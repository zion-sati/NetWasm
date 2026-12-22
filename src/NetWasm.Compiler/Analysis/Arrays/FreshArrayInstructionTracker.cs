// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class FreshArrayInstructionTracker : IFreshArrayInstructionTracker
{
    public bool Track(CilInstruction instruction, List<FreshArrayFact> slots, Dictionary<int, int> locals, IReadOnlySet<int> exposed)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32 when instruction.Operand is CilOperand.ConstantI4 constant:
                slots.Add(new(constant.Value, null));
                return true;
            case CilOperation.NewArray:
                // A negative count throws; its length proves no index, since none is both >= 0 and below it.
                slots[^1] = new(null, slots[^1].Constant);
                return true;
            case CilOperation.Duplicate:
                slots.Add(slots[^1]);
                return true;
            case CilOperation.LoadLocal:
                slots.Add(locals.TryGetValue(((CilOperand.Index)instruction.Operand).Value, out var held)
                    ? new(null, held)
                    : FreshArrayFact.Unknown);
                return true;
            case CilOperation.StoreLocal:
                var local = ((CilOperand.Index)instruction.Operand).Value;
                if (slots[^1] is { Length: { } stored } && !exposed.Contains(local)) locals[local] = stored;
                else locals.Remove(local);
                slots.RemoveAt(slots.Count - 1);
                return true;
        }
        if (CilStackEffects.Of(instruction) is not var (pops, pushes)) return false;
        slots.RemoveRange(slots.Count - pops, pops);
        slots.AddRange(Enumerable.Repeat(FreshArrayFact.Unknown, pushes));
        return true;
    }
}
