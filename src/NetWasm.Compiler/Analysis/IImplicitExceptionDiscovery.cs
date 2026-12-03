// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IImplicitExceptionDiscovery
{
    // The exceptions the instruction can throw on its own, but those the body's proofs rule out.
    ImmutableArray<ReachabilityExceptionRequirement> Discover(CilMethodBody body, CilInstruction instruction);
}
