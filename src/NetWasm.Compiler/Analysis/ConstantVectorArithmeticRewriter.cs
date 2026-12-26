// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A call that only computes on the constant vectors pushed right before it becomes the constant it returns, as in the lane
// indices System.Numerics.Matrix4x4 works out: ((Create(0, 1, 0, 1) * Create(0x04040404)) + Create(...)).AsByte(). Binaryen
// folds these too, but only here do the shuffle rules (ConstantShuffleRewriter) read the result as constant indices.
// No branch or protected region enters between the first constant and the call.
internal sealed class ConstantVectorArithmeticRewriter(IConstantVectorFolder folder, INonFallthroughEntryFinder entries) :
    IMethodRewriteRule
{
    private readonly IConstantVectorFolder _folder = folder ?? throw new ArgumentNullException(nameof(folder));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Proofs name instructions by offset, which the rewrite renumbers; they are made after it.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || body.ArrayStoreProof is not null)
        {
            return body;
        }
        var instructions = body.Instructions;
        IReadOnlySet<int>? entries = null;
        List<CilInstruction>[]? replacements = null;
        // The constants pushed right before the instruction, and the instructions that push them.
        var constants = new List<CilOperand.VectorBytes>();
        var producers = new List<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (constants.Count > 0 && (entries ??= _entries.Find(body)).Contains(instruction.Offset)) Forget();
            if (instruction is { Operation: CilOperation.LoadVector128, Operand: CilOperand.VectorBytes value })
            {
                Push(index, value);
            }
            else if (constants.Count > 0 && _folder.Fold(instruction, constants) is { } folded)
            {
                replacements ??= [.. instructions.Select(static original => new List<CilInstruction> { original })];
                var kept = constants.Count - folded.Operands;
                foreach (var producer in producers.Skip(kept)) replacements[producer].Clear();
                constants.RemoveRange(kept, folded.Operands);
                producers.RemoveRange(kept, folded.Operands);
                replacements[index] = [instruction with { Operation = CilOperation.LoadVector128, Operand = folded.Value }];
                Push(index, folded.Value);
            }
            else
            {
                Forget();
            }
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        void Push(int producer, CilOperand.VectorBytes constant)
        {
            producers.Add(producer);
            constants.Add(constant);
        }

        void Forget()
        {
            producers.Clear();
            constants.Clear();
        }
    }
}
