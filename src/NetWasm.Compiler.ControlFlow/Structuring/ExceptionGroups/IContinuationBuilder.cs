// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The code of a group's continuations.
internal interface IContinuationBuilder
{
    ImmutableArray<StructuredExceptionContinuationDraft> Build(
        ControlFlowStructuringState state,
        ExceptionGroupSource group,
        ContinuationTarget[] targets);
}
