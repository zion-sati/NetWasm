// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal interface IRvaSpanDominanceProver
{
    // The candidates whose every read comes after the store: later in the store's block, or in a block the store's block dominates.
    RvaSpanCandidates Prove(CilMethodBody body, RvaSpanCandidates candidates);
}
