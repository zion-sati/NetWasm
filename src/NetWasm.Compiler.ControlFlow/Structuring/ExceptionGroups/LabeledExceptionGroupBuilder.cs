// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A group whose continuations get their code where the range around it is laid out (LabeledRangeStructurer).
internal sealed class LabeledExceptionGroupBuilder(
    INestedGroupRangeStructurer ranges,
    IExceptionClauseBuilder clauses) : IExceptionGroupBuilder
{
    private readonly INestedGroupRangeStructurer _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly IExceptionClauseBuilder _clauses = clauses ?? throw new ArgumentNullException(nameof(clauses));

    public IEnumerable<HeapCall<StructuredExceptionGroupDraft>> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        int continuationBoundary,
        HeapRecursion<StructuredExceptionGroupDraft> recursion)
    {
        var built = new Dictionary<ExceptionGroupSource, StructuredExceptionGroupDraft>();
        foreach (var child in inputs.Tree.Children[group])
        {
            yield return HeapCall.Call(Build(inputs, child, continuationBoundary, recursion));
            built.Add(child, recursion.Result);
        }

        var inTry = built.Keys.Where(child => inputs.Tree.Placements[child].Scope.Kind == ExceptionScopeKind.Protected);
        yield return HeapCall.Return(new StructuredExceptionGroupDraft(
            group.TryOffset,
            group.TryLength,
            [new StructuredExceptionCodeDraft(_ranges.Structure(
                inputs.State, group.TryOffset, group.TryLength, [.. inTry.Select(child => built[child])]))],
            _clauses.Build(inputs, group, built),
            [.. inputs.LeaveTargets[group].Select(target =>
                new StructuredExceptionContinuationDraft(target, StructuredSequenceDraft.Empty))]));
    }
}
