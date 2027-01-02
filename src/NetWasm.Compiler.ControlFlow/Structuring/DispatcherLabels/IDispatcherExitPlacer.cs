// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface IDispatcherExitPlacer
{
    // The range's code with each exit's own code where its target block stands, followed by a branch to end.
    StructuredSequenceDraft Place(
        StructuredSequenceDraft range,
        ImmutableArray<StructuredDispatcherExitDraft> exits,
        int end);
}
