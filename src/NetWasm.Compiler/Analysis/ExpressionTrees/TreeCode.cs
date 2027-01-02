// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// A body that builds expression trees, with the instruction that made each value on its stacks and the one store of each
// local that has one.
internal sealed record TreeCode(ValidatedControlFlowGraph Validated, StackSlotOrigins Origins, IReadOnlyDictionary<int, int> SoleStores)
{
    public ImmutableArray<CilInstruction> Instructions => Validated.Graph.MethodBody.Instructions;

    // The instruction before the consumer that pushed the value `depth` below the top of the consumer's stack.
    public int? Producer(int consumer, int depth)
    {
        var offset = Instructions[consumer].Offset;
        return Validated.InstructionEntryStacks.TryGetValue(offset, out var stack) && stack.Length > depth &&
            Origins.Producer(offset, stack.Length - 1 - depth) is { } producer && producer < consumer
                ? producer
                : null;
    }
}
