// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal sealed class DerivedSumReader : IDerivedSumReader
{
    private readonly IOriginStackAligner _aligner;
    private readonly IValueOriginTracker _tracker;

    public DerivedSumReader(IOriginStackAligner aligner, IValueOriginTracker tracker)
    {
        _aligner = aligner ?? throw new ArgumentNullException(nameof(aligner));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
    }

    public DerivedSums Read(ValidatedControlFlowGraph controlFlow, ArrayLoopInduction loop, IReadOnlyDictionary<int, int> stores)
    {
        var graph = controlFlow.Graph;
        var derived = new Dictionary<int, ValueOrigin>();
        if (graph.Successors[loop.GuardBlock].Where(loop.LoopBlocks.Contains).ToArray() is not [var entry] ||
            graph.Predecessors[entry].Any(block => block != loop.GuardBlock))
            return new(-1, derived);
        var origins = new List<ValueOrigin>();
        var copies = new Dictionary<int, ValueOrigin>();
        var none = new Dictionary<int, ValueOrigin>();
        foreach (var instruction in graph.GetBlock(entry).Instructions)
        {
            if (instruction.Offset == loop.IncrementOffset) break;
            _aligner.Align(origins, copies, none, controlFlow.InstructionEntryStacks[instruction.Offset]);
            // Taken as it is stored: what the block does after it, such as reading through an address, may lose the
            // stack's origins, but not the sum the local holds.
            if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } &&
                origins[^1] is { Local: not null, Base: not null, Constant: false, Length: false } sum &&
                sum.Local != stored && sum.Base != stored && sum.Term != stored && stores.GetValueOrDefault(stored) == 1)
                derived[stored] = sum;
            _tracker.Track(instruction, origins, copies);
        }
        return new(entry, derived);
    }
}
