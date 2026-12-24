// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The innermost loop around a group whose labels a continuation of the group can use to go on at its target: a target in the
// loop or its exit. Null when there is none.
internal interface IInternalLoopFinder
{
    LoopRegion? Find(ExceptionGroupInputs inputs, ExceptionGroupSource group, int target);
}
