// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Composes the liveness analysis.
internal static class CilLivenessAnalyzerFactory
{
    internal static CilLivenessAnalyzer Create() => new(
        new FlowPredecessorFinder(new InstructionEdgeFinder(), new FilterEndEdgeFinder(), new ProtectedBlockEdgeFinder()),
        new VariableTouchReader(), new ExposedReadFinder(), new LiveRangeMarker());
}
