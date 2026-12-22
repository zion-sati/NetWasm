// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class DeadCopyPropagator(ISlotAccessCounter accessCounter, INonFallthroughEntryFinder entries) : ICopyPropagator
{
    private readonly ISlotAccessCounter _accessCounter = accessCounter ?? throw new ArgumentNullException(nameof(accessCounter));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Propagate(CilMethodBody body, HashSet<int> folded)
    {
        var instructions = body.Instructions;
        var accesses = _accessCounter.Count(instructions);
        var entries = _entries.Find(body);
        List<CilInstruction>[]? replacements = null;
        for (var store = 1; store < instructions.Length; store++)
        {
            if (instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var destination } } ||
                !folded.Contains(destination) ||
                instructions[store - 1] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } } ||
                source == destination || entries.Contains(instructions[store].Offset) ||
                accesses.Stores[destination] is not [_] || accesses.Addressed.Contains(destination) ||
                accesses.Addressed.Contains(source) ||
                (uint)destination >= (uint)body.LocalSignatureTypes.Length ||
                body.LocalSignatureTypes[destination] is not { IsValueType: true } type ||
                !type.Equals(body.LocalSignatureTypes[source]))
            {
                continue;
            }
            var reads = new List<int>();
            var sourceStored = false;
            var leaves = false;
            for (var index = store + 1; index < instructions.Length && reads.Count < accesses.Loads.GetValueOrDefault(destination); index++)
            {
                if (entries.Contains(instructions[index].Offset))
                {
                    leaves = true;
                    break;
                }
                switch (instructions[index])
                {
                    case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } } when read == destination:
                        if (sourceStored) leaves = true;
                        reads.Add(index);
                        break;
                    case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var written } } when written == source:
                        sourceStored = true;
                        break;
                }
                if (leaves) break;
            }
            if (leaves || reads.Count != accesses.Loads.GetValueOrDefault(destination)) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[store - 1] = [];
            replacements[store] = [];
            foreach (var read in reads)
            {
                replacements[read] = [instructions[read] with { Operand = new CilOperand.Index(source) }];
            }
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }
}
