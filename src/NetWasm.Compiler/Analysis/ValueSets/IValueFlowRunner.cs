// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets.Reach;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal interface IValueFlowRunner
{
    // The value flow over a finished program, once for each scope, each from nothing.
    ValueFlowRuns Run(ReachableProgram program, ReachabilityRoots roots, ImmutableArray<ValueFlowScope> scopes);
}
