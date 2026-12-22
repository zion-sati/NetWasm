// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface ILoopCheckCollector
{
    // Whether the candidate is a check of this kind, adding to the set what it proves or tests of it.
    bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks);
}
