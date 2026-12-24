// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The tests against null of a reference parameter every caller passes one that is not null, decided: `ldarg;
// brtrue` (or brfalse) becomes a branch taken (or not), `ldarg; dup; brtrue` keeps the value it tests and branches,
// as `p ?? fallback` and `p ?? throw` do, and `ldarg; ldnull; ceq` (or cgt.un) pushes the answer. A test that a
// branch enters in the middle is left as it is.
internal sealed class ParameterNullTestDecider : IParameterNullTestDecider
{
    public Dictionary<int, CilInstruction> Decide(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        var tested = new Dictionary<int, CilInstruction>();
        if (!known.Any(static constant => constant is ScalarConstant.NonNull)) return tested;
        var entered = instructions.Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>().Select(static target => target.Offset).ToHashSet();
        for (var position = 0; position + 1 < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not ScalarConstant.NonNull ||
                entered.Contains(instructions[position + 1].Offset))
            {
                continue;
            }
            var next = instructions[position + 1];
            var after = position + 2 < instructions.Length && !entered.Contains(instructions[position + 2].Offset)
                ? instructions[position + 2]
                : null;
            switch (next.Operation)
            {
                case CilOperation.BranchIfTrue:
                    tested[position] = Nop(instructions[position]);
                    tested[position + 1] = next with { Operation = CilOperation.Branch };
                    break;
                case CilOperation.BranchIfFalse:
                    tested[position] = Nop(instructions[position]);
                    tested[position + 1] = Nop(next);
                    break;
                // C# tests a value it keeps (?? and ?.) only with brtrue.
                case CilOperation.Duplicate when after is { Operation: CilOperation.BranchIfTrue }:
                    tested[position + 1] = Nop(next);
                    tested[position + 2] = after with { Operation = CilOperation.Branch };
                    break;
                case CilOperation.LoadNull when after is { Operation: CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned }:
                    tested[position] = Nop(instructions[position]);
                    tested[position + 1] = Nop(next);
                    tested[position + 2] = after with
                    {
                        Operation = CilOperation.LoadInt32,
                        Operand = new CilOperand.ConstantI4(after.Operation == CilOperation.CompareEqual ? 0 : 1),
                    };
                    break;
            }
        }
        return tested;

        static CilInstruction Nop(CilInstruction instruction) =>
            instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
    }
}
