// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public sealed class InstructionSuccessorFinder : IInstructionSuccessorFinder
{
    // The instructions control never passes from to the next one.
    private static readonly ImmutableHashSet<CilOperation> Terminators =
    [
        CilOperation.Branch, CilOperation.Leave, CilOperation.Return, CilOperation.Throw, CilOperation.Rethrow,
        CilOperation.EndFinally, CilOperation.EndFilter,
    ];

    public IReadOnlyList<int> Find(CilInstruction instruction, int index, IReadOnlyDictionary<int, int> indexes, int count)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(indexes);
        var successors = new List<int>(2);
        if (!Terminators.Contains(instruction.Operation) && index + 1 < count)
        {
            successors.Add(index + 1);
        }
        // A method body's switches are lowered to branches when it is decoded.
        if (instruction.Operand is CilOperand.BranchTarget target)
        {
            successors.Add(indexes[target.Offset]);
        }
        return successors;
    }
}
