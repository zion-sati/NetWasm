// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal sealed class KeptBlockWriter(ISplitTargetReader targets) : IKeptBlockWriter
{
    private readonly ISplitTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public void Write(LabeledCode code, RegionSplit split, BasicBlock block, int? handlerOf)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(split);
        ArgumentNullException.ThrowIfNull(block);
        var label = new CodeLabel.Block(block.Index, handlerOf);
        code.Starts.Add(label, code.Instructions.Count);
        foreach (var instruction in block.Instructions) code.Instructions.Add(new(instruction, Target(split, instruction, handlerOf)));
        code.Ends.Add(label, code.Instructions.Count);
    }

    // A fault handler ends where it does and leaves for nowhere, so a copy's branches stay in the copy.
    private CodeLabel? Target(RegionSplit split, CilInstruction instruction, int? handlerOf)
    {
        if (instruction.Operand is not CilOperand.BranchTarget { Offset: var offset }) return null;
        var target = split.Graph.GetBlockAtOffset(offset).Index;
        return handlerOf is null ? _targets.Read(split, target) : new CodeLabel.Block(target, handlerOf);
    }
}
