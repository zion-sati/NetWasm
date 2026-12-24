// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal interface IRvaSpanRewriter
{
    // The body with each candidate's store removed and its reads replaced by the span's constant address and length.
    CilMethodBody Rewrite(CilMethodBody body, RvaSpanCandidates candidates);
}
