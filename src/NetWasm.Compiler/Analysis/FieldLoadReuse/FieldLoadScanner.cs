// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class FieldLoadScanner(IAddressTakenVariableFinder addressTaken) : IFieldLoadScanner
{
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public FieldLoadScan Scan(CilMethodBody body, ControlFlowGraph graph, ExceptionalFlow flow) => new(
        graph.Blocks.Select(static block => block.StartOffset).ToHashSet(),
        flow.FilterBlocks.SelectMany(block => graph.GetBlock(block).Instructions)
            .Select(static instruction => instruction.Offset).ToHashSet(),
        _addressTaken.Find(body.Instructions),
        body.Instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadFieldAddress or CilOperation.LoadStaticFieldAddress)
            .Select(instruction => CilOperands.FieldKey(instruction.Operand))
            .ToHashSet());
}
