// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IPlacedExceptionGroupSelector
{
    ImmutableArray<StructuredExceptionGroupDraft> Select(
        ControlFlowStructuringState state,
        ValidatedControlFlowGraph validated,
        ImmutableArray<StructuredExceptionGroupDraft> topLevel,
        StructuredSequenceDraft body);
}
