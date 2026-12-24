// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// Walks back from the call through instructions whose stack effects are known and that neither branch nor call.
internal sealed class ArgumentProducerFinder(ILanePreservationClassifier preservation) : IArgumentProducerFinder
{
    private readonly ILanePreservationClassifier _preservation = preservation ?? throw new ArgumentNullException(nameof(preservation));

    public int? Find(ImmutableArray<CilInstruction> instructions, int call, int depth)
    {
        var need = depth;
        for (var index = call - 1; index >= 0; index--)
        {
            var instruction = instructions[index];
            if (!_preservation.Preserves(instruction.Operation) || CilStackEffects.Of(instruction) is not { } effect ||
                instruction.Operation == CilOperation.Duplicate)
            {
                return null;
            }
            // Each instruction that keeps lanes pushes one value at most (dup, which pushes two, is refused above).
            if (need < effect.Pushes) return index;
            need += effect.Pops - effect.Pushes;
        }
        return null;
    }
}
