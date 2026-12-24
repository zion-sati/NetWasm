// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal interface IAnalyzedMethodPublisher
{
    // Applies what one method's analysis found to the closure.
    void Publish(ReachabilitySession session, ReachableMethodAnalysis analysis);
}
