// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal sealed class ManagedAggregateOutgoingKindReader : IManagedAggregateOutgoingKindReader
{
    public ImmutableArray<CliValueKind> Read(
        StructuredMethod method,
        StructuredBlockDefinition block,
        int instructionIndex)
    {
        if (instructionIndex + 1 < block.Instructions.Length)
        {
            return method.InstructionEntryStacks[
                block.Instructions[instructionIndex + 1].Offset];
        }
        if (block.Exit.GetOffset() is { } offset)
        {
            return method.InstructionEntryStacks[offset];
        }
        var successors = block.Exit.GetSuccessors();
        return successors.Length == 0
            ? []
            : method.Blocks[successors[0]].EntryStack;
    }
}
