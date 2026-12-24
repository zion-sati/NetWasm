// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The state names each group by its try's entry only while the range is structured.
internal sealed class NestedGroupRangeStructurer(IBlockRangeStructurer ranges) : INestedGroupRangeStructurer
{
    private readonly IBlockRangeStructurer _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));

    public StructuredSequenceDraft Structure(
        ControlFlowStructuringState state,
        int offset,
        int length,
        IReadOnlyList<StructuredExceptionGroupDraft> groups)
    {
        foreach (var group in groups) state.ExceptionGroupsByEntry.Add(Entry(state, group), group);
        try
        {
            return _ranges.Structure(state, offset, length);
        }
        finally
        {
            foreach (var group in groups) state.ExceptionGroupsByEntry.Remove(Entry(state, group));
        }
    }

    private static int Entry(ControlFlowStructuringState state, StructuredExceptionGroupDraft group) =>
        state.Graph.GetBlockAtOffset(group.TryOffset).Index;
}
