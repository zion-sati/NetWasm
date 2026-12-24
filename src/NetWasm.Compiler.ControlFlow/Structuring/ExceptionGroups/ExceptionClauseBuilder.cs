// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ExceptionClauseBuilder(
    INestedGroupRangeStructurer nestedRanges,
    IEndFinallyPlacer endFinallies) : IExceptionClauseBuilder
{
    private readonly INestedGroupRangeStructurer _nestedRanges = nestedRanges ?? throw new ArgumentNullException(nameof(nestedRanges));
    private readonly IEndFinallyPlacer _endFinallies = endFinallies ?? throw new ArgumentNullException(nameof(endFinallies));

    public ImmutableArray<StructuredExceptionClauseDraft> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built)
    {
        var nested = inputs.Tree.Children[group].ToLookup(
            child => (inputs.Tree.Placements[child].Scope.Kind, inputs.Tree.Placements[child].Scope.ClauseIndex),
            child => built[child]);
        return [.. group.Regions.Select(Clause)];

        StructuredExceptionClauseDraft Clause(CilExceptionRegion region, int index)
        {
            var handler = Range(region.HandlerOffset, region.HandlerLength, ExceptionScopeKind.Handler, index);
            return new(
                region,
                // A finally or fault handler is left by falling out of its end, so its endfinally ends it.
                region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault
                    ? _endFinallies.Place(handler)
                    : handler,
                region.FilterOffset is int filter
                    ? Range(filter, region.HandlerOffset - filter, ExceptionScopeKind.Filter, index)
                    : null);
        }

        StructuredSequenceDraft Range(int offset, int length, ExceptionScopeKind kind, int clause) =>
            _nestedRanges.Structure(inputs.State, offset, length, [.. nested[(kind, clause)]]);
    }
}
