// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IBrokenRelianceFinder
{
    // The parameters a call passes a constant that a specialization relied on no call passing.
    ImmutableArray<BrokenReliance> Find(Dictionary<string, HashSet<ScalarConstant>?[]> relied, ManagedMethodBody[] bodies, bool[] open,
        HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets);
}
