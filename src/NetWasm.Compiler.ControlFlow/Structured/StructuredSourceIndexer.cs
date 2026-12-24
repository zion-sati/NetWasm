// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredSourceIndexer : IStructuredSourceIndexer
{
    public StructuredSourceIndex Index(ImmutableArray<CilInstruction> source)
    {
        var byOffset = new Dictionary<int, CilInstruction>();
        var offsets = ImmutableArray.CreateBuilder<int>(source.Length);
        var previous = -1;
        foreach (var instruction in source)
        {
            // Strictly ascending offsets are unique ones.
            if (instruction.Offset <= previous || instruction.NextOffset <= instruction.Offset)
            {
                throw new InvalidOperationException(
                    "Structured source instructions are not strictly ordered and unique.");
            }
            byOffset.Add(instruction.Offset, instruction);
            offsets.Add(instruction.Offset);
            previous = instruction.Offset;
        }
        return new(source, byOffset, offsets.MoveToImmutable());
    }
}
