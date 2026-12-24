// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

// Roots what a split build's stand-ins call, where the method is the one that loads a piece from the host.
internal interface ILazyPieceStopRecorder
{
    void Record(ReachabilitySession session, MethodInstanceModel method);
}
