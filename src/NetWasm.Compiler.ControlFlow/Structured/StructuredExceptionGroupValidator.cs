// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionGroupValidator(IStructuredExceptionClauseValidator clauses) : IStructuredExceptionGroupValidator
{
    private readonly IStructuredExceptionClauseValidator _clauses = clauses ?? throw new ArgumentNullException(nameof(clauses));

    public void Validate(StructuredExceptionGroupId key, StructuredExceptionGroup group, StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(method);
        if (key != group.Id) throw new InvalidOperationException("An exception-group key does not match its identity.");
        if (group.TryOffset < 0 || group.TryLength <= 0)
            throw new InvalidOperationException("An exception group has an invalid protected source range.");
        if (group.ProtectedBlocks.IsDefaultOrEmpty ||
            group.ProtectedBlocks.Distinct().Count() != group.ProtectedBlocks.Length ||
            group.ProtectedBlocks.Any(block =>
                !method.Blocks.TryGetValue(block, out var definition) ||
                definition.StartOffset < group.TryOffset ||
                definition.StartOffset >= group.TryOffset + group.TryLength))
        {
            throw new InvalidOperationException(
                "An exception group has inconsistent protected block facts.");
        }
        var continuationIds = new HashSet<StructuredContinuationId>();
        foreach (var continuation in group.NormalContinuations)
        {
            if (!continuationIds.Add(continuation.Id))
                throw new InvalidOperationException("An exception group contains a duplicate continuation identity.");
            if (!method.Blocks.TryGetValue(continuation.Target, out var target) ||
                target.StartOffset != continuation.TargetOffset)
            {
                throw new InvalidOperationException("An exception continuation has an inconsistent target.");
            }
        }
        if (group.ContinuationJoinBlock is { } join && !method.Blocks.ContainsKey(join))
            throw new InvalidOperationException("An exception continuation join references an unknown block.");
        foreach (var clause in group.Clauses) _clauses.Validate(clause, method);
    }
}
