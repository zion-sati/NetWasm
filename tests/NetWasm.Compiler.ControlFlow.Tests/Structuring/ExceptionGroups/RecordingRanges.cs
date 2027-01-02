// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Structures each range as code numbered by where it is entered, and records it with the groups named by then.
internal sealed class RecordingRanges : IBlockRangeStructurer
{
    public List<(int Entry, int Start, int End, int? Join, int[] Named)> Ranges { get; } = [];

    // The code of a range entered at an offset, in place of its number.
    public Dictionary<int, StructuredSequenceDraft> Bodies { get; } = [];

    public Action<ControlFlowStructuringState>? Structuring { get; set; }

    public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int offset, int length) =>
        Structure(state, offset, offset, offset + length, null);

    public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int entry, int start, int end, int? join)
    {
        Ranges.Add((entry, start, end, join, [.. state.ExceptionGroupsByEntry.Keys.Order()]));
        Structuring?.Invoke(state);
        return Bodies.GetValueOrDefault(entry) ?? Code(entry);
    }
}
