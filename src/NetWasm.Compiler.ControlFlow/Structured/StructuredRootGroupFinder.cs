// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structured;

// Found without recursion.
internal sealed class StructuredRootGroupFinder : IStructuredRootGroupFinder
{
    public IReadOnlyList<StructuredExceptionGroupId> Find(StructuredSequence sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var search = new RootGroupSearch();
        search.Walk(sequence, default);
        return search.Groups;
    }

    private sealed class RootGroupSearch : StructuredSequenceWalker<ValueTuple>
    {
        public List<StructuredExceptionGroupId> Groups { get; } = [];

        protected override void VisitLeaf(StructuredRegion region, ValueTuple context)
        {
            if (region is StructuredExceptionRegion exception)
            {
                Groups.Add(exception.Group);
            }
        }
    }
}
