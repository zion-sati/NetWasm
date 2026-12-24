// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class LoopBoundReader : ILoopBoundReader
{
    public LoopTest? Read(ImmutableArray<CilInstruction> instructions, int bound, int counter)
    {
        if (bound + 3 < instructions.Length &&
            ArrayLoopInstructions.IsArray(instructions[bound], counter) &&
            instructions[bound + 1].Operation == CilOperation.LoadArrayLength &&
            instructions[bound + 2].Operation == CilOperation.ConvertInt32 &&
            instructions[bound + 3].Operation == CilOperation.BranchIfLessThanSigned)
        {
            return new LoopTest(
                [ArrayLoopInstructions.Copy(instructions[bound]), ArrayLoopInstructions.Copy(instructions[bound + 1]), ArrayLoopInstructions.Copy(instructions[bound + 2])],
                bound + 3);
        }
        if (bound + 1 >= instructions.Length) return null;
        var branch = instructions[bound + 1].Operation;
        if (branch == CilOperation.BranchIfLessThanSigned &&
            (instructions[bound].Operation == CilOperation.LoadInt32 || ArrayLoopInstructions.IsArray(instructions[bound], counter)))
        {
            return new LoopTest([ArrayLoopInstructions.Copy(instructions[bound])], bound + 1);
        }
        if (branch == CilOperation.BranchIfLessThanOrEqualSigned &&
            instructions[bound].Operand is CilOperand.ConstantI4 { Value: < int.MaxValue and var last } &&
            instructions[bound].Operation == CilOperation.LoadInt32)
        {
            return new LoopTest([new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(last + 1))], bound + 1);
        }
        return null;
    }
}
