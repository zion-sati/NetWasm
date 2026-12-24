// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

// An address is used as a field read when the next instruction of its block reads a field through it.
internal sealed class AggregateFieldUseReader(IFieldProjectionResolver projections) : IAggregateFieldUseReader
{
    private readonly IFieldProjectionResolver _projections = projections ??
        throw new ArgumentNullException(nameof(projections));

    public AggregateFieldUses Read(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var types = graph.MethodBody.LocalSignatureTypes;
        var uses = ImmutableDictionary.CreateBuilder<int, AggregateFieldUse>();
        var otherwiseAddressed = ImmutableHashSet.CreateBuilder<int>();
        foreach (var block in graph.Blocks)
        {
            for (var index = 0; index < block.Instructions.Length; index++)
            {
                var address = block.Instructions[index];
                if (address.Operation != CilOperation.LoadLocalAddress) continue;

                var local = ((CilOperand.Index)address.Operand).Value;
                if ((uint)local < (uint)types.Length &&
                    index + 1 < block.Instructions.Length &&
                    address.NextOffset == block.Instructions[index + 1].Offset &&
                    _projections.Resolve(types[local], block.Instructions[index + 1]) is { } projection)
                {
                    uses.Add(address.Offset, new(local, projection));
                }
                else
                {
                    otherwiseAddressed.Add(local);
                }
            }
        }

        return new(uses.ToImmutable(), otherwiseAddressed.ToImmutable());
    }
}
