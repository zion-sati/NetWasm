// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FinalValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FinalValues;

public sealed class LinearFormTests
{
    [Fact]
    public void SumsAndProductsWrapAndDropWhatCancels()
    {
        var first = LinearForm.Of((false, 1));
        var second = LinearForm.Of((true, 1));

        var sum = first.Times(3).Plus(second).Plus(LinearForm.Of(7));
        Assert.Equal((3, 1, 0, 7), (sum.CoefficientOf((false, 1)), sum.CoefficientOf((true, 1)), sum.CoefficientOf((false, 2)), sum.Constant));

        var difference = sum.Plus(first.Times(-3));
        Assert.Equal([(true, 1)], difference.Coefficients.Keys);

        // 2^31 of a value twice is none of it.
        Assert.Empty(first.Times(int.MinValue).Times(2).Coefficients);
        Assert.Equal(int.MinValue, LinearForm.Of(int.MaxValue).Plus(LinearForm.Of(1)).Constant);
        Assert.Throws<ArgumentNullException>(() => first.Plus(null!));
    }
}
