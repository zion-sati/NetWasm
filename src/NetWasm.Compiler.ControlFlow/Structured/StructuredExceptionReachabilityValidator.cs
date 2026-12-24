// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExceptionReachabilityValidator(
    IStructuredRootGroupFinder roots,
    IStructuredExceptionReferenceFinder references,
    IStructuredExceptionParentMatcher parents) : IStructuredExceptionReachabilityValidator
{
    private readonly IStructuredRootGroupFinder _roots = roots ?? throw new ArgumentNullException(nameof(roots));
    private readonly IStructuredExceptionReferenceFinder _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly IStructuredExceptionParentMatcher _parents = parents ?? throw new ArgumentNullException(nameof(parents));

    public void Validate(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var rootGroups = _roots.Find(method.Body).Distinct().ToArray();
        var visited = new HashSet<StructuredExceptionGroupId>();
        foreach (var root in rootGroups) Visit(root, null, method, visited);
        if (!visited.SetEquals(method.ExceptionGroups.Keys))
            throw new InvalidOperationException("The structured method contains an unreachable exception group.");
    }

    // Each group the root reaches, depth first, each after the groups its code holds; the groups being walked wait in a
    // heap stack with the groups they still reference.
    private void Visit(
        StructuredExceptionGroupId root,
        StructuredExceptionGroupId? rootParent,
        StructuredMethod method,
        HashSet<StructuredExceptionGroupId> visited)
    {
        var walking = new Stack<(StructuredExceptionGroupId Id, IEnumerator<StructuredExceptionReference> Referenced)>();
        Enter(root, rootParent);
        while (walking.TryPeek(out var current))
        {
            if (current.Referenced.MoveNext())
            {
                Enter(current.Referenced.Current.Group, current.Referenced.Current.Parent);
            }
            else
            {
                walking.Pop().Referenced.Dispose();
                visited.Add(current.Id);
            }
        }

        void Enter(StructuredExceptionGroupId id, StructuredExceptionGroupId? expectedParent)
        {
            if (!method.ExceptionGroups.TryGetValue(id, out var group))
                throw new InvalidOperationException("Structured control flow references an unknown exception group.");
            if (!_parents.Matches(group.Parent, expectedParent, method))
                throw new InvalidOperationException("A structured exception group has an inconsistent parent.");
            if (visited.Contains(id)) return;
            walking.Push((id, _references.Find(group).GetEnumerator()));
        }
    }
}
