// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal interface IContinuationJoiner
{
    // The group's continuations, ended before the block where those that run on meet, if they do.
    JoinedContinuations Join(ExceptionGroupInputs inputs, ExceptionGroupSource group, ContinuationTarget[] targets, int continuationBoundary);
}
