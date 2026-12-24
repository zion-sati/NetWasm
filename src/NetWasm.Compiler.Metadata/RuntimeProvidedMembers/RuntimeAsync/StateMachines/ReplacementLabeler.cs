// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class ReplacementLabeler : IReplacementLabeler
{
    public CilBodyElement Label(CilBodyElement element, ImmutableArray<CilBodyLocal> locals, ImmutableDictionary<int, CilBodyLabel> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        return element switch
        {
            CilBodyElement.Instruction
            {
                Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                Operand: CilOperand.Index { Value: var local },
            } instruction => new CilBodyElement.LocalInstruction(instruction.Operation, locals[local]),
            CilBodyElement.Instruction { Operand: CilOperand.BranchTarget branch } instruction =>
                new CilBodyElement.Branch(instruction.Operation, labels[branch.Offset]),
            _ => element,
        };
    }
}
