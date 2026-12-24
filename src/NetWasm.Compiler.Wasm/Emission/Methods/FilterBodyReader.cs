// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class FilterBodyReader : IFilterBodyReader
{
    public IEnumerable<CilInstruction> Read(StructuredMethod method, StructuredSequence? body)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (body is null) return [];
        var blocks = new BlockList();
        blocks.Walk(body, default);
        return blocks.Blocks.SelectMany(block => method.Blocks[block].Instructions);
    }

    // The blocks of the sequence's occurrences in reading order, outside exception regions, each once.
    private sealed class BlockList : StructuredOccurrenceWalker<ValueTuple>
    {
        private readonly HashSet<StructuredBlockId> _seen = [];

        public List<StructuredBlockId> Blocks { get; } = [];

        protected override void VisitOccurrence(StructuredBlockOccurrence occurrence, ValueTuple context)
        {
            if (_seen.Add(occurrence.Block)) Blocks.Add(occurrence.Block);
        }
    }
}
