// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IParameterCallerReader
{
    // The methods that call the method, and whether what they pass the parameter is among the values seen.
    ImmutableArray<ParameterCaller> Read(string method, int parameter, HashSet<ScalarConstant> seen, ManagedMethodBody[] bodies, bool[] open,
        HashSet<ScalarConstant>?[]?[] inputs, ImmutableArray<ConstantCallEvaluation>[] calls, int[]?[][] callTargets);
}
