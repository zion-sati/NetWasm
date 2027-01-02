// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class FirstKnownCallEvaluator(ImmutableArray<IKnownCallEvaluator> evaluators) : IKnownCallEvaluator
{
    public ScalarConstant? Evaluate(MethodInstanceModel method, IReadOnlyList<ScalarConstant> arguments) =>
        evaluators.Select(evaluator => evaluator.Evaluate(method, arguments)).FirstOrDefault(static known => known is not null);
}
