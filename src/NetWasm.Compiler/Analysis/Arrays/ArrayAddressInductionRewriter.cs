// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayAddressInductionRewriter
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// Counted loops read their arrays' elements through references (IArrayAddressInductionWriter) when every data
// reference taken before a loop is proven: the loop's condition throws on the same null array first, or the object
// null-check planner proves the array not null there. A data reference counts as a null check to the planner, so one
// loop's could vouch for a later loop's: the body is written again without those it does not prove, and kept only when
// that leaves none unproven. The bounds proof is rebuilt for the new body.
internal sealed class ArrayAddressInductionRewriter(
    IArrayAddressInductionWriter writer,
    INonNullReferenceFinder nonNullReferences,
    IArrayBoundsCheckEliminator bounds,
    bool enabled) : IArrayAddressInductionRewriter
{
    private readonly IArrayAddressInductionWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly INonNullReferenceFinder _nonNullReferences = nonNullReferences ??
        throw new ArgumentNullException(nameof(nonNullReferences));
    private readonly IArrayBoundsCheckEliminator _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || _writer.Write(body, []) is not { } induction) return body;
        var nullable = NullableAccesses(induction);
        if (!nullable.IsEmpty)
        {
            if (_writer.Write(body, nullable) is not { } rest || !NullableAccesses(rest).IsEmpty) return body;
            induction = rest;
        }
        return _bounds.Rewrite(induction.Body);
    }

    // The first accesses of the data references that nothing proves are not of a null array.
    private ImmutableHashSet<int> NullableAccesses(ArrayAddressInduction induction)
    {
        if (induction.UnprovenDataReferences.IsEmpty) return [];
        var nonNull = _nonNullReferences.Find(induction.Body);
        return [.. induction.UnprovenDataReferences.Where(reference => !nonNull.Contains(reference.Offset)).Select(static reference => reference.Access)];
    }
}
