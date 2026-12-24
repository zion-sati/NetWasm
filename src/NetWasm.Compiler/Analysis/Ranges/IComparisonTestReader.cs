// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IComparisonTestReader
{
    // What the result of a signed comparison or an equality of the two values on top says of them, or null.
    ComparisonTest? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack);
}
