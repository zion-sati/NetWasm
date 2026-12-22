// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IReachedTypeReader
{
    // The types the closure has reached, by definition and as constructed.
    IEnumerable<CliTypeIdentity> Read(ReachabilitySession session);
}
