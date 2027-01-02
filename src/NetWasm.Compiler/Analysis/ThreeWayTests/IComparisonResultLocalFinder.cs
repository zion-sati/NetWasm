// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

internal interface IComparisonResultLocalFinder
{
    // The locals that may hold what a CompareTo returned: stored once, right after a select, and nothing takes their address.
    IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions);
}
