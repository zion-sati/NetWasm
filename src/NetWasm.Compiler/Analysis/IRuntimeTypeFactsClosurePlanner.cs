// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IRuntimeTypeFactsClosurePlanner
{
    ImmutableArray<CliTypeIdentity> Plan(
        ImmutableArray<CliTypeIdentity> seeds,
        RuntimeTypeFactReads reads);

    // The types the seeds' closure requires that known, a closure planned before with the same reads, did not, which
    // known then holds: a closure that grows plans only what its new seeds reach.
    ImmutableArray<CliTypeIdentity> Plan(
        ImmutableArray<CliTypeIdentity> seeds,
        RuntimeTypeFactsClosure known);
}
