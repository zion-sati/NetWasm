// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IRangeStateJoiner
{
    // The state that holds both states' values.
    RangeState Join(RangeState previous, RangeState next, IntegerRange?[] bounds, ImmutableArray<CliValueKind> kinds,
        RangeWidening widening);
}
