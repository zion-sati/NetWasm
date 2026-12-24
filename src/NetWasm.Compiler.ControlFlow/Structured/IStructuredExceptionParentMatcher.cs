// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredExceptionParentMatcher
{
    // Whether the parent a group names is the group whose code holds it, or another form of that group.
    bool Matches(StructuredExceptionGroupId? parent, StructuredExceptionGroupId? expected, StructuredMethod method);
}
