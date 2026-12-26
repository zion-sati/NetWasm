// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class ValueComparisonReaderTests
{
    private static readonly int[] Values = [int.MinValue, -129, -1, 0, 1, 2, 3, 63, 64, 126, 127, 128, 129, 1000, int.MaxValue];

    // Each comparison as C# answers it: whatever a value does, the reader says it may.
    public static TheoryData<CilOperation, string> Operations => new()
    {
        { CilOperation.CompareEqual, "==" }, { CilOperation.BranchIfEqual, "==" }, { CilOperation.BranchIfNotEqual, "!=" },
        { CilOperation.CompareLessThanSigned, "<" }, { CilOperation.BranchIfLessThanSigned, "<" },
        { CilOperation.CompareGreaterThanSigned, ">" }, { CilOperation.BranchIfGreaterThanSigned, ">" },
        { CilOperation.BranchIfLessThanOrEqualSigned, "<=" }, { CilOperation.BranchIfGreaterThanOrEqualSigned, ">=" },
        { CilOperation.CompareLessThanUnsigned, "<u" }, { CilOperation.BranchIfLessThanUnsigned, "<u" },
        { CilOperation.CompareGreaterThanUnsigned, ">u" }, { CilOperation.BranchIfGreaterThanUnsigned, ">u" },
        { CilOperation.BranchIfLessThanOrEqualUnsigned, "<=u" }, { CilOperation.BranchIfGreaterThanOrEqualUnsigned, ">=u" },
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public void AllowsWhatEachValueDoes(CilOperation operation, string sign)
    {
        foreach (var constant in Values)
        {
            foreach (var constantIsFirst in new[] { false, true })
            {
                var test = new ValueComparisonReader().Read(operation, constant, constantIsFirst)!.Value;
                foreach (var value in Values)
                {
                    var passes = constantIsFirst ? Holds(constant, sign, value) : Holds(value, sign, constant);
                    Assert.True((passes ? test.Passes : test.Fails).Contains(value), $"{value} {sign} {constant}, first {constantIsFirst}");
                }
            }
        }
    }

    // And says no more of a value it tells apart from others, next to a constant it does too.
    [Theory]
    [MemberData(nameof(Operations))]
    public void DecidesASmallValueAgainstASmallConstant(CilOperation operation, string sign)
    {
        foreach (var constantIsFirst in new[] { false, true })
        {
            var test = new ValueComparisonReader().Read(operation, 64, constantIsFirst)!.Value;
            foreach (var value in new[] { 0, 63, 64, 65, 127 })
            {
                var passes = constantIsFirst ? Holds(64, sign, value) : Holds(value, sign, 64);
                Assert.False((passes ? test.Fails : test.Passes).Contains(value), $"{value} {sign} 64, first {constantIsFirst}");
            }
        }
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, false)]
    [InlineData(CilOperation.BranchIfFalse, true)]
    public void ABranchOnOneValueComparesItToZero(CilOperation operation, bool zeroPasses)
    {
        var test = new ValueComparisonReader().Read(operation, 0)!.Value;
        Assert.Equal(zeroPasses, test.Passes.Contains(0));
        Assert.Equal(!zeroPasses, test.Passes.Contains(9));
        Assert.Equal(test.Passes.Complement, test.Fails);
    }

    [Fact]
    public void ReadsNothingElse() => Assert.Null(new ValueComparisonReader().Read(CilOperation.Add, 1));

    private static bool Holds(int left, string sign, int right) => sign switch
    {
        "==" => left == right,
        "!=" => left != right,
        "<" => left < right,
        ">" => left > right,
        "<=" => left <= right,
        ">=" => left >= right,
        "<u" => (uint)left < (uint)right,
        ">u" => (uint)left > (uint)right,
        "<=u" => (uint)left <= (uint)right,
        _ => (uint)left >= (uint)right,
    };
}
