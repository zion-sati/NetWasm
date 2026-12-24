// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal interface IRvaSpanUseFinder
{
    // The definitions whose local is read only by loads of its value or by loads of one of the span's own fields from its
    // address, each with the instruction indices of those reads; any other use of the local rules its definition out.
    RvaSpanCandidates Find(CilMethodBody body, IReadOnlySet<int> entries, IReadOnlyDictionary<int, RvaSpanDefinition> definitions);
}
