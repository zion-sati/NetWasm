// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow.Structured;

// A group's parent is the group whose code holds it, or another form of that group: structuring can lay out one IL
// group in more than one form, copies that share its try range, and a nested group names one of them.
internal sealed class StructuredExceptionParentMatcher : IStructuredExceptionParentMatcher
{
    public bool Matches(StructuredExceptionGroupId? parent, StructuredExceptionGroupId? expected, StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return parent == expected ||
               (parent is { } named && expected is { } holder &&
                method.ExceptionGroups.TryGetValue(named, out var parentGroup) &&
                method.ExceptionGroups.TryGetValue(holder, out var holderGroup) &&
                (parentGroup.TryOffset, parentGroup.TryLength) == (holderGroup.TryOffset, holderGroup.TryLength));
    }
}
