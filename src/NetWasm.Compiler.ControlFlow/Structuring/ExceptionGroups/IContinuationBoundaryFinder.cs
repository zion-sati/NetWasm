// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Up to where the continuations of each of a group's children may run: the next child in the same scope, or the scope's end.
// The children come in try order, and their boundaries in the same order.
internal interface IContinuationBoundaryFinder
{
    int[] Find(ExceptionGroupTree tree, ExceptionGroupSource[] children);
}
