// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionClauseValidator : IStructuredExceptionClauseValidator
{
    public void Validate(StructuredExceptionClause clause, StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(clause);
        ArgumentNullException.ThrowIfNull(method);
        if (clause.HandlerOffset < 0 || clause.HandlerLength <= 0)
            throw new InvalidOperationException("An exception clause has an invalid handler source range.");
        if (clause.Kind == CilExceptionRegionKind.Catch && clause.CatchType is null && clause.CatchTypeIdentity is null)
            throw new InvalidOperationException("A catch clause has no catch type.");
        if (clause.Kind != CilExceptionRegionKind.Catch && (clause.CatchType is not null || clause.CatchTypeIdentity is not null))
            throw new InvalidOperationException("A non-catch clause carries a catch type.");
        if (!method.Blocks.TryGetValue(clause.HandlerBlock, out var handler) ||
            handler.StartOffset != clause.HandlerOffset)
        {
            throw new InvalidOperationException(
                "An exception clause has an inconsistent handler block.");
        }
        if (clause.Kind == CilExceptionRegionKind.Filter)
        {
            if (clause.FilterOffset is not int filterOffset ||
                clause.FilterBody is null ||
                clause.FilterBlock is not { } filterBlock ||
                !method.Blocks.TryGetValue(filterBlock, out var filter) ||
                filter.StartOffset != filterOffset)
                throw new InvalidOperationException("A filter clause has no filter source and body.");
        }
        else if (clause.FilterOffset is not null ||
                 clause.FilterBody is not null ||
                 clause.FilterBlock is not null)
        {
            throw new InvalidOperationException("A non-filter clause carries filter facts.");
        }
    }
}
