// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IUnsettledRelianceFinder
{
    // Those of the reliances found broken in an earlier program whose call may still be in this one.
    ImmutableArray<BrokenReliance> Find(ImmutableArray<BrokenReliance> earlier, Dictionary<string, HashSet<ScalarConstant>?[]> relied,
        ManagedMethodBody[] bodies, bool[] open, HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls,
        int[]?[][] callTargets);
}
