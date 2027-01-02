// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal sealed class RepeatedCodeReader : IRepeatedCodeReader
{
    public IReadOnlyList<RepeatedCode> Read(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var walk = new RepetitionWalk();
        walk.Walk(method.Body, -1);
        return walk.Found;
    }

    // The context is the position of the innermost repeated code.
    private sealed class RepetitionWalk : StructuredSequenceWalker<int>
    {
        private const int ExitBody = 2;

        private readonly List<HashSet<StructuredBlockId>> _blocks = [];
        private readonly Dictionary<StructuredRegion, int> _positions = new(ReferenceEqualityComparer.Instance);

        public List<RepeatedCode> Found { get; } = [];

        protected override void VisitLeaf(StructuredRegion region, int context)
        {
            switch (region)
            {
                case StructuredCode code:
                    Add(code.Occurrence, context);
                    break;
                case StructuredSwitch table:
                    Add(table.Head, context);
                    break;
            }
        }

        protected override void Enter(StructuredRegion region, int context)
        {
            switch (region)
            {
                case StructuredIf conditional:
                    Add(conditional.Condition, context);
                    break;
                case StructuredLoop loop:
                    Open(region, context);
                    if (loop.Condition is { } condition) Add(condition, _positions[region]);
                    break;
                case StructuredPostTestLoop loop:
                    Open(region, context);
                    Add(loop.Condition, _positions[region]);
                    break;
                case StructuredLabeledLoop:
                    Open(region, context);
                    break;
                case StructuredDispatcher dispatcher:
                    Open(region, context);
                    foreach (var block in dispatcher.Blocks) Add(block.Occurrence, _positions[region]);
                    break;
            }
        }

        // A loop's exit body and a dispatcher's exits run after it.
        protected override int EnterBody(StructuredRegion region, int index, int context) => region switch
        {
            StructuredLoop or StructuredPostTestLoop when index == ExitBody => context,
            StructuredLoop or StructuredPostTestLoop or StructuredLabeledLoop => _positions[region],
            _ => context,
        };

        private void Open(StructuredRegion region, int context)
        {
            _positions[region] = Found.Count;
            var blocks = new HashSet<StructuredBlockId>();
            _blocks.Add(blocks);
            Found.Add(new(context, blocks));
        }

        private void Add(StructuredBlockOccurrence occurrence, int context)
        {
            if (context >= 0) _blocks[context].Add(occurrence.Block);
        }
    }
}
