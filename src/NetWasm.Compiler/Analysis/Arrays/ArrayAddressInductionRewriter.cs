// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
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
// loop's could vouch for a later loop's; the method is left alone when any is unproven, so each one the planner
// relies on is proven itself. The bounds proof is rebuilt for the new body.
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
        if (!enabled || _writer.Write(body) is not { } induction) return body;
        if (!induction.UnprovenDataReferences.IsEmpty &&
            !induction.UnprovenDataReferences.All(_nonNullReferences.Find(induction.Body).Contains))
        {
            return body;
        }
        return _bounds.Rewrite(induction.Body);
    }
}
