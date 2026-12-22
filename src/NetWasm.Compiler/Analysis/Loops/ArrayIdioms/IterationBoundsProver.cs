// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class IterationBoundsProver : IIterationBoundsProver
{
    public bool Prove(LoopFacts facts, int? start, CilInstruction[] end, CilInstruction[] arrays)
    {
        int? last = end switch
        {
            [{ Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } }] => value,
            [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } },
            { Operation: CilOperation.LoadArrayLength }, ..] when facts.Lengths.TryGetValue(local, out var length) => length,
            _ => null,
        };
        return start is >= 0 and var first && last is { } bound && first < bound &&
            arrays.All(array => array is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
                facts.Lengths.TryGetValue(local, out var length) && bound <= length);
    }
}
