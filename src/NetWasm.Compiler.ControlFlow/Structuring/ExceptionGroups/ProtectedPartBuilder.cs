// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ProtectedPartBuilder(
    INestedGroupRangeStructurer nestedRanges) : IProtectedPartBuilder
{
    private readonly INestedGroupRangeStructurer _nestedRanges = nestedRanges ?? throw new ArgumentNullException(nameof(nestedRanges));

    public ImmutableArray<StructuredExceptionPartDraft> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built)
    {
        var nested = inputs.Tree.Children[group]
            .Where(child => inputs.Tree.Placements[child].Scope.Kind == ExceptionScopeKind.Protected)
            .Select(child => built[child])
            .ToArray();
        if (nested.Length == 0 || inputs.OneRangeGroups.Contains(group))
        {
            return [Code(group.TryLength, nested)];
        }
        // What follows a nested group, up to the next one, is its continuations' code.
        var before = nested[0].TryOffset - group.TryOffset;
        var parts = nested.Select(StructuredExceptionPartDraft (child) => new StructuredNestedExceptionGroupDraft(child));
        return before > 0 ? [Code(before, []), .. parts] : [.. parts];

        StructuredExceptionCodeDraft Code(int length, StructuredExceptionGroupDraft[] groups) =>
            new(_nestedRanges.Structure(inputs.State, group.TryOffset, length, groups));
    }
}
