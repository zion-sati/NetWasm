// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal sealed class LoopCheckScanner : ILoopCheckScanner
{
    private readonly IOriginStackAligner _aligner;
    private readonly ILoopCheckCollector _collector;
    private readonly IValueOriginTracker _tracker;

    public LoopCheckScanner(IOriginStackAligner aligner, ILoopCheckCollector collector, IValueOriginTracker tracker)
    {
        _aligner = aligner ?? throw new ArgumentNullException(nameof(aligner));
        _collector = collector ?? throw new ArgumentNullException(nameof(collector));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
    }

    public LoopCheckSet Scan(
        ValidatedControlFlowGraph controlFlow, ArrayLoopInduction loop, LoopChanges changes, DerivedSums derived)
    {
        var graph = controlFlow.Graph;
        var checks = new LoopCheckSet();
        // Every block of the body: the guard's taken branch enters it, so each runs only once the guard holds.
        foreach (var blockIndex in loop.LoopBlocks.Where(block => block != loop.GuardBlock))
        {
            // The first block computes the sums; until it stores one, the local still holds the last iteration's.
            var seed = blockIndex == derived.Entry ? new Dictionary<int, ValueOrigin>() : derived.Sums;
            var origins = new List<ValueOrigin>();
            var copies = new Dictionary<int, ValueOrigin>(seed);
            foreach (var instruction in graph.GetBlock(blockIndex).Instructions)
            {
                if (instruction.Offset == loop.IncrementOffset) break;
                var stack = controlFlow.InstructionEntryStacks[instruction.Offset];
                // A block may begin with values on the stack, as an element's address a compound assignment keeps
                // across the reads of its right side; their origins are unknown, the locals' sums are not.
                _aligner.Align(origins, copies, seed, stack);
                _collector.Collect(new(instruction, blockIndex, stack, origins, loop, changes), checks);
                _tracker.Track(instruction, origins, copies);
            }
        }
        return checks;
    }
}
