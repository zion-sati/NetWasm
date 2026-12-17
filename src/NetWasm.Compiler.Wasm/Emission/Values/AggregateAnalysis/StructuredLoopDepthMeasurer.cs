// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal sealed class StructuredLoopDepthMeasurer : IStructuredLoopDepthMeasurer
{
    public Dictionary<StructuredBlockId, int> Measure(StructuredSequence body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var measurement = new Measurement();
        measurement.Walk(body, 0);
        return measurement.Depths;
    }

    // Each block's deepest loop nesting, walked without recursion; the context is the loop depth. A loop's condition
    // and a dispatcher's blocks are inside it, a loop's exit body and a dispatcher's exits are not.
    private sealed class Measurement : StructuredSequenceWalker<int>
    {
        public Dictionary<StructuredBlockId, int> Depths { get; } = [];

        protected override void VisitLeaf(StructuredRegion region, int depth)
        {
            switch (region)
            {
                case StructuredCode code:
                    Add(code.Occurrence, depth);
                    break;
                case StructuredSwitch table:
                    Add(table.Head, depth);
                    foreach (var block in table.Chain)
                    {
                        Add(block, depth);
                    }
                    break;
            }
        }

        protected override void Enter(StructuredRegion region, int depth)
        {
            switch (region)
            {
                case StructuredIf conditional:
                    Add(conditional.Condition, depth);
                    break;
                case StructuredLoop loop:
                    Add(loop.Condition, depth + 1);
                    break;
                case StructuredPostTestLoop loop:
                    Add(loop.Condition, depth + 1);
                    break;
                case StructuredDispatcher dispatcher:
                    foreach (var block in dispatcher.Blocks)
                    {
                        Add(block.Occurrence, depth + 1);
                    }
                    break;
            }
        }

        protected override int EnterBody(StructuredRegion region, int index, int depth) => region switch
        {
            StructuredLoop or StructuredPostTestLoop when index < 2 => depth + 1,
            StructuredLabeledLoop => depth + 1,
            _ => depth,
        };

        private void Add(StructuredBlockOccurrence? occurrence, int depth)
        {
            if (occurrence is not null)
            {
                Depths[occurrence.Block] = Math.Max(Depths.GetValueOrDefault(occurrence.Block), depth);
            }
        }
    }
}
