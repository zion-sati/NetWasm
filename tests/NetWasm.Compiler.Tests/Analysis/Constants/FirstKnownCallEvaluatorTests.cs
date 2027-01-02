// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantComparisonEvaluatorTests;

public sealed class FirstKnownCallEvaluatorTests
{
    private static readonly MethodInstanceModel Method = StringMethod("op_Equality", true, Text, Text);

    [Fact]
    public void TheFirstEvaluatorThatKnowsTheCallAnswers()
    {
        Assert.Equal(new ScalarConstant.Int32(1), new FirstKnownCallEvaluator([new Fixed(null), new Fixed(1), new Fixed(2)]).Evaluate(Method, []));
        Assert.Null(new FirstKnownCallEvaluator([new Fixed(null)]).Evaluate(Method, []));
    }

    private sealed class Fixed(int? value) : IKnownCallEvaluator
    {
        public ScalarConstant? Evaluate(MethodInstanceModel method, IReadOnlyList<ScalarConstant> arguments) =>
            value is { } known ? new ScalarConstant.Int32(known) : null;
    }
}
