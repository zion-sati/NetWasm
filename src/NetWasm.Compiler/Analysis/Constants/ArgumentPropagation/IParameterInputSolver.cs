// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IParameterInputSolver
{
    // The values each target's direct callers pass for each parameter; null for a method no call reaches.
    HashSet<ScalarConstant>?[]?[] Solve(ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] reached, bool[] open);
}
