// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal interface IWithheldRestFinder
{
    // The instructions of a reached method that run and never end, in the order of its blocks.
    ImmutableArray<ValueEnding> Find(ValueFlowMethod method);
}
