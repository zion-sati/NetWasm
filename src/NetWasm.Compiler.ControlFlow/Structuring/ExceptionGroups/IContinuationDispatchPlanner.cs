// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The dispatcher that takes all of a group's continuations, or null when the group needs none.
internal interface IContinuationDispatchPlanner
{
    PendingContinuationDispatcher? Plan(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        int continuationBoundary,
        ContinuationTarget[] targets,
        ImmutableArray<StructuredExceptionContinuationDraft> continuations);
}
