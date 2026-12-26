// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// By class, as a body inlined brings the objects it makes: its callers made those before by calling it, so the number of
// all objects says nothing of what a fusion removed.
internal sealed class ReplaceableObjectCounter(IReplaceableConstructionReader constructions) : IReplaceableObjectCounter
{
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public IReadOnlyDictionary<string, int> Count(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions
            .Select(_constructions.Read).OfType<ReplaceableConstruction>()
            .GroupBy(static construction => construction.Type.CanonicalName, StringComparer.Ordinal)
            .ToDictionary(static made => made.Key, static made => made.Count(), StringComparer.Ordinal);
    }
}
