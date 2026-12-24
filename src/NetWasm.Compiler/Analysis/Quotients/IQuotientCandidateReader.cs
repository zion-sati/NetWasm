// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Quotients;

// The divisions and remainders whose operands are pushed just before them and hold what they held at any reuse.
internal interface IQuotientCandidateReader
{
    QuotientCandidates Read(ValidatedControlFlowGraph controlFlow);
}
