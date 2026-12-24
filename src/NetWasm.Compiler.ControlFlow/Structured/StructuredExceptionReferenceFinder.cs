// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionReferenceFinder(IStructuredRootGroupFinder roots) : IStructuredExceptionReferenceFinder
{
    private readonly IStructuredRootGroupFinder _roots = roots ?? throw new ArgumentNullException(nameof(roots));

    public IEnumerable<StructuredExceptionReference> Find(StructuredExceptionGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return Read(group);
    }

    private IEnumerable<StructuredExceptionReference> Read(StructuredExceptionGroup group)
    {
        foreach (var nested in group.ProtectedParts.OfType<StructuredNestedExceptionGroup>())
            yield return new(nested.Group, group.Id);
        foreach (var code in group.ProtectedParts.OfType<StructuredExceptionCode>())
            foreach (var referenced in _roots.Find(code.Body)) yield return new(referenced, group.Id);
        foreach (var clause in group.Clauses)
        {
            foreach (var referenced in _roots.Find(clause.HandlerBody)) yield return new(referenced, group.Id);
            if (clause.FilterBody is not null)
                foreach (var referenced in _roots.Find(clause.FilterBody)) yield return new(referenced, group.Id);
        }
        foreach (var continuation in group.NormalContinuations)
            foreach (var referenced in _roots.Find(continuation.Body)) yield return new(referenced, group.Parent);
        if (group.ContinuationDispatcher is not null)
        {
            foreach (var exit in group.ContinuationDispatcher.Exits)
                foreach (var referenced in _roots.Find(exit.Body)) yield return new(referenced, group.Parent);
        }
    }
}
