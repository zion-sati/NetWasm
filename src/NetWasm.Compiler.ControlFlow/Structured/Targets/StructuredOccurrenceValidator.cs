// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal sealed class StructuredOccurrenceValidator : IStructuredOccurrenceValidator
{
    public void Validate(
        StructuredBlockOccurrence occurrence,
        StructuredMethod method,
        StructuredExceptionGroupId? activeGroup,
        bool allowConditional)
    {
        var block = method.RequireBlock(occurrence.Block);
        if (!allowConditional && block.Exit is StructuredConditionalExit)
            throw new InvalidOperationException("A conditional block is not represented by a structured condition.");
        if (block.Exit is not StructuredLeaveExit leave)
        {
            if (occurrence.LeaveContinuation is not null)
                throw new InvalidOperationException("A non-leave block carries a leave continuation.");
            return;
        }
        if (occurrence.Role == StructuredBlockRole.RoutingReplica)
        {
            if (occurrence.LeaveContinuation is not null)
                throw new InvalidOperationException("A routing-only leave replica carries a continuation.");
            return;
        }
        if (activeGroup is null || occurrence.LeaveContinuation is null)
            throw new InvalidOperationException(
                $"Executing leave block {occurrence.Block.Value} ({occurrence.Role}) has no active structured continuation.");
        var continuation = method.ExceptionGroups[activeGroup.Value].NormalContinuations
            .SingleOrDefault(candidate => candidate.Id == occurrence.LeaveContinuation.Value)
            ?? throw new InvalidOperationException("An executing leave block references an unknown continuation.");
        if (continuation.Target != leave.Target)
            throw new InvalidOperationException("An executing leave continuation targets a different block.");
    }
}
