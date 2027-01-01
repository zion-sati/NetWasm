// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface IReplacedExceptionRecorder
{
    // Makes what ends the throw of a replaced exception reachable once the program has a throw and a clean-up, which may throw too.
    void Record(ReachabilitySession session, ReachableMethodAnalysis analysis);
}
