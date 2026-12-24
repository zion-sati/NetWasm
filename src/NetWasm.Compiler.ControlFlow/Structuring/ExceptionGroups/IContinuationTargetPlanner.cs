// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Where each of a group's continuations goes on, in the order of the group's leave targets.
internal interface IContinuationTargetPlanner
{
    ContinuationTarget[] Plan(ExceptionGroupInputs inputs, ExceptionGroupSource group, int continuationBoundary);
}
