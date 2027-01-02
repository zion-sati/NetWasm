// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// What the constant argument reduction knows from round to round of one analysis.
internal sealed class ConstantReliances
{
    // What each method the reducer specialized relied on its callers passing, by parameter (null where it relied on
    // nothing), across every specialization of it this compile: a later call passing another value is one none of them
    // saw, and the specialized body would read the wrong value (IBrokenRelianceFinder).
    public Dictionary<string, HashSet<ScalarConstant>?[]> Relied { get; } = new(StringComparer.Ordinal);

    // What was found broken, until a reduction's program shows that it holds.
    public ImmutableArray<BrokenReliance> Broken { get; set; } = [];

    // The methods whose reliance was found broken at the start of a round (BrokenRelianceReducer).
    public HashSet<string> Contradicted { get; } = new(StringComparer.Ordinal);

    // The methods whose specializations were taken back (WithdrawnSpecializationReducer), which get no other one.
    public HashSet<string> Withdrawn { get; } = new(StringComparer.Ordinal);
}
