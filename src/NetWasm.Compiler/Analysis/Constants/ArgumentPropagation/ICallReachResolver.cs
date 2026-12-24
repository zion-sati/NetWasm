// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface ICallReachResolver
{
    // The places of the methods each call may pass its arguments to: a direct call's method, or the targets of a
    // virtual call's listed site that take as many arguments, each once (a site not listed passes nothing).
    int[]?[] Resolve(CallReach reach, ImmutableArray<ConstantCallEvaluation> calls);
}
