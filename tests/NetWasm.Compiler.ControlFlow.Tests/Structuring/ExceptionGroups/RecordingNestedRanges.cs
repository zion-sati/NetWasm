// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Structures each range as code numbered by its offset, and records it with the trys of the groups it was given.
internal sealed class RecordingNestedRanges : INestedGroupRangeStructurer
{
    public List<(int Offset, int Length, string Groups)> Ranges { get; } = [];

    public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int offset, int length,
        IReadOnlyList<StructuredExceptionGroupDraft> groups)
    {
        Ranges.Add((offset, length, string.Join(",", groups.Select(group => group.TryOffset))));
        return Code(offset);
    }
}
