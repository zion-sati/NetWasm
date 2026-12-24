// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionIdentityValidator : IStructuredExceptionIdentityValidator
{
    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.TopLevelExceptionGroups.Distinct().Count() != method.TopLevelExceptionGroups.Length)
            throw new InvalidOperationException("A top-level exception group is listed more than once.");
        foreach (var topLevel in method.TopLevelExceptionGroups)
        {
            if (!method.ExceptionGroups.TryGetValue(topLevel, out var topLevelGroup) || topLevelGroup.Parent is not null)
                throw new InvalidOperationException("A top-level exception identity is unknown or has a parent.");
        }
    }
}
