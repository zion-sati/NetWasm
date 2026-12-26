// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.Intrinsics;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Conditional;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// The comparison selected for each relation, called on every pair of values, NaN among the floating ones, marks the lanes
// where the scalar comparison holds; its Any and All forms, by which a search stops, agree with those lanes.
public sealed class LaneComparisonMethodSelectorTests
{
    private static readonly double[] Values = [double.NaN, double.NegativeInfinity, -1, -0.0, 0, 1, double.PositiveInfinity];

    public static TheoryData<int, bool> Relations()
    {
        var data = new TheoryData<int, bool>();
        foreach (var relation in Enum.GetValues<ComparisonRelation>())
        {
            data.Add((int)relation, false);
            data.Add((int)relation, true);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Relations))]
    public void FloatingLanesMatchWhereTheScalarComparisonHolds(int relation, bool unordered)
    {
        var method = new LaneComparisonMethodSelector().Select((ComparisonRelation)relation, unordered);
        foreach (var left in Values)
        {
            foreach (var right in Values)
            {
                // Equal never holds for NaN and not equal always does, whether or not the branch says unordered.
                var expected = double.IsNaN(left) || double.IsNaN(right)
                    ? (ComparisonRelation)relation switch
                    {
                        ComparisonRelation.Equal => false,
                        ComparisonRelation.NotEqual => true,
                        _ => unordered,
                    }
                    : Holds((ComparisonRelation)relation, left < right ? -1 : left > right ? 1 : 0);

                Assert.Equal(expected, Matches(method, Vector128.Create(left), Vector128.Create(right)));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Relations))]
    public void IntegerLanesMatchWhereTheScalarComparisonHolds(int relation, bool unordered)
    {
        // Integers are always ordered, so both forms of a relation answer alike.
        var method = new LaneComparisonMethodSelector().Select((ComparisonRelation)relation, unordered);
        foreach (var left in (int[])[int.MinValue, -1, 0, 1, int.MaxValue])
        {
            foreach (var right in (int[])[int.MinValue, -1, 0, 1, int.MaxValue])
            {
                Assert.Equal(Holds((ComparisonRelation)relation, left.CompareTo(right)),
                    Matches(method, Vector128.Create(left), Vector128.Create(right)));
            }
        }
    }

    // One lane matching among others that do not: a search must stop there.
    [Theory]
    [MemberData(nameof(Relations))]
    public void ASingleMatchingLaneStopsASearch(int relation, bool unordered)
    {
        var method = new LaneComparisonMethodSelector().Select((ComparisonRelation)relation, unordered);
        var values = (int[])[-1, 0, 1];
        var matching = values.First(value => Holds((ComparisonRelation)relation, value.CompareTo(0)));
        var other = values.First(value => !Holds((ComparisonRelation)relation, value.CompareTo(0)));
        for (var lane = 0; lane < 4; lane++)
        {
            Assert.True(Stops(method, Vector128.Create(other).WithElement(lane, matching), Vector128<int>.Zero));
        }
        Assert.False(Stops(method, Vector128.Create(other), Vector128<int>.Zero));
    }

    private static bool Holds(ComparisonRelation relation, int order) => relation switch
    {
        ComparisonRelation.Equal => order == 0,
        ComparisonRelation.NotEqual => order != 0,
        ComparisonRelation.Less => order < 0,
        ComparisonRelation.LessOrEqual => order <= 0,
        ComparisonRelation.Greater => order > 0,
        _ => order >= 0,
    };

    // The answer of the mask form, which every lane shares here, once the search's form has agreed with it.
    private static bool Matches<T>(LaneComparisonMethod method, Vector128<T> left, Vector128<T> right)
    {
        var mask = (Vector128<T>)Call<T>(method.Name, left, right);
        var set = Vector128.ExtractMostSignificantBits(method.Complemented ? ~mask : mask);
        Assert.Contains(set, new[] { 0u, (1u << Vector128<T>.Count) - 1 });
        Assert.Equal(set != 0, Stops(method, left, right));
        return set != 0;
    }

    private static bool Stops<T>(LaneComparisonMethod method, Vector128<T> left, Vector128<T> right) =>
        (bool)Call<T>(method.Name + (method.Complemented ? "All" : "Any"), left, right) != method.Complemented;

    private static object Call<T>(string name, Vector128<T> left, Vector128<T> right) =>
        typeof(Vector128).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(candidate => candidate.Name == name && candidate.GetParameters().Length == 2 && candidate.IsGenericMethodDefinition)
            .MakeGenericMethod(typeof(T)).Invoke(null, [left, right])!;
}
