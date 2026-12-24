// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// SingleConstantCallEvaluator answers RuntimeHelpers.IsKnownConstant of a float constant with true, and a
// trigonometric function of one with its value, where the evaluator knows it.
public sealed class SingleConstantCallEvaluatorTests
{
    [Fact]
    public void IsKnownConstantIsTrue()
    {
        var functions = new FixedClassifier(SingleTrigonometricFunction.Sin);
        var trigonometry = new FixedTrigonometry(0.25f);
        var result = new SingleConstantCallEvaluator(new FixedIntrinsics(RuntimeIntrinsic.IsKnownConstant), functions, trigonometry)
            .Evaluate(Method(), 0.5f);

        Assert.Equal(new CilOperand.ConstantI4(1), result);
        Assert.Empty(functions.Asked);
        Assert.Empty(trigonometry.Asked);
    }

    // A function's value is the evaluator's, for the function the classifier names and the argument; another
    // intrinsic is no answer of its own.
    [Theory]
    [InlineData(null)]
    [InlineData(RuntimeIntrinsic.FloatingCopySign)]
    public void AFunctionIsItsValue(RuntimeIntrinsic? intrinsic)
    {
        var method = Method();
        var trigonometry = new FixedTrigonometry(0.25f);
        var result = new SingleConstantCallEvaluator(new FixedIntrinsics(intrinsic), new FixedClassifier(SingleTrigonometricFunction.Cos), trigonometry)
            .Evaluate(method, 0.5f);

        Assert.Equal(new CilOperand.ConstantF4(0.25f), result);
        Assert.Equal([(SingleTrigonometricFunction.Cos, 0.5f)], trigonometry.Asked);
    }

    [Fact]
    public void AnArgumentWithoutAValueHasNoAnswer() => Assert.Null(
        new SingleConstantCallEvaluator(new FixedIntrinsics(null), new FixedClassifier(SingleTrigonometricFunction.Tan), new FixedTrigonometry(null))
            .Evaluate(Method(), 1e30f));

    [Fact]
    public void AnotherMethodHasNoAnswer()
    {
        var trigonometry = new FixedTrigonometry(0.25f);
        Assert.Null(new SingleConstantCallEvaluator(new FixedIntrinsics(null), new FixedClassifier(null), trigonometry).Evaluate(Method(), 0.5f));
        Assert.Empty(trigonometry.Asked);
    }

    [Fact]
    public void ANullMethodThrows() => Assert.Throws<ArgumentNullException>(() =>
        new SingleConstantCallEvaluator(new FixedIntrinsics(null), new FixedClassifier(null), new FixedTrigonometry(null)).Evaluate(null!, 0f));

    private sealed class FixedIntrinsics(RuntimeIntrinsic? intrinsic) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic found)
        {
            found = intrinsic.GetValueOrDefault();
            return intrinsic is not null;
        }
    }

    private sealed class FixedClassifier(SingleTrigonometricFunction? function) : ISingleTrigonometryCallClassifier
    {
        internal List<MethodInstanceModel> Asked { get; } = [];

        public SingleTrigonometricFunction? Classify(MethodInstanceModel method)
        {
            Asked.Add(method);
            return function;
        }
    }

    private sealed class FixedTrigonometry(float? value) : ISingleTrigonometryEvaluator
    {
        internal List<(SingleTrigonometricFunction, float)> Asked { get; } = [];

        public float? Evaluate(SingleTrigonometricFunction function, float x)
        {
            Asked.Add((function, x));
            return value;
        }
    }
}
