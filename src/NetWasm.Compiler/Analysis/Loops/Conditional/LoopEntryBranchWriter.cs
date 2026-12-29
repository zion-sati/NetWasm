// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A loop is read from the branch that enters it, as C# writes one in front of a loop tested at its end. A loop the code before
// it runs into, as one a query's methods were inlined to, gets such a branch, to where it would have gone anyway. A protected
// block is entered by the code that runs into it, so a loop that one starts with gets none.
internal sealed class LoopEntryBranchWriter : ILoopEntryBranchWriter
{
    public EnteredLoops Write(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var starts = instructions.Select(static instruction => (instruction.Offset, Target: (instruction.Operand as CilOperand.BranchTarget)?.Offset))
            .Where(static branch => branch.Target <= branch.Offset).Select(static branch => branch.Target!.Value).ToHashSet();
        starts.ExceptWith(body.ExceptionRegions.Select(static region => region.TryOffset));
        var before = Enumerable.Range(0, instructions.Length - 1)
            .Where(index => starts.Contains(instructions[index + 1].Offset) && FallsThrough(instructions[index].Operation)).ToHashSet();
        if (before.Count == 0) return new(body, before);
        var written = RenumberedInstructions.Splice(body, [.. instructions.Select((instruction, index) => before.Contains(index)
            ? new List<CilInstruction> { instruction, Instruction(CilOperation.Branch, new CilOperand.BranchTarget(instructions[index + 1].Offset)) }
            : [instruction])]);
        // Each stands behind its instruction and those written before it.
        return new(written, before.Order().Select(static (index, earlier) => index + 1 + earlier).ToHashSet());
    }

    private static bool FallsThrough(CilOperation operation) => operation is not (CilOperation.Branch or CilOperation.Leave or CilOperation.Return or
        CilOperation.Throw or CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter);
}
