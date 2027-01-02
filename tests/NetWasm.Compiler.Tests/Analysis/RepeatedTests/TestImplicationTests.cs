// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

// Every pair of branches against every pair of a few values: the answer is the one way the later branch goes wherever the
// earlier one went as it did, and none where it goes both.
public sealed class TestImplicationTests
{
    private static readonly int[] Values = [int.MinValue, -2, -1, 0, 1, 2, int.MaxValue];

    public static TheoryData<CilOperation, bool> Earlier()
    {
        var data = new TheoryData<CilOperation, bool>();
        foreach (var branch in BranchOrders.All)
        {
            data.Add(branch, true);
            data.Add(branch, false);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Earlier))]
    public void TheLaterBranchGoesTheOnlyWayTheValuesAllow(CilOperation earlier, bool taken)
    {
        var orders = new BranchOrderReader();
        var pairs = Values.SelectMany(static left => Values.Select(right => (Left: left, Right: right)))
            .Where(pair => BranchOrders.Takes(earlier, pair.Left, pair.Right) == taken)
            .ToArray();

        foreach (var later in BranchOrders.All)
        {
            var ways = pairs.Select(pair => BranchOrders.Takes(later, pair.Left, pair.Right)).Distinct().ToArray();

            var decided = new TestImplication().Decide(orders.Read(earlier)!.Value, taken, orders.Read(later)!.Value);

            Assert.True(decided == (ways.Length == 1 ? ways[0] : null), $"{later}: {decided}");
        }
    }
}
