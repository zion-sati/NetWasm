// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

public sealed class BranchOrderReaderTests
{
    private static readonly int[] Values = [int.MinValue, -1, 0, 1, int.MaxValue];

    public static TheoryData<CilOperation> Branches() => [.. BranchOrders.All];

    [Theory]
    [MemberData(nameof(Branches))]
    public void ABranchIsTakenInTheOrdersRead(CilOperation branch)
    {
        var order = new BranchOrderReader().Read(branch)!.Value;

        foreach (var left in Values)
        {
            foreach (var right in Values)
            {
                var lies = (order.Unsigned ? ((uint)left).CompareTo((uint)right) : left.CompareTo(right)) switch
                {
                    < 0 => ValueOrder.Below,
                    0 => ValueOrder.Same,
                    _ => ValueOrder.Above,
                };
                Assert.Equal(BranchOrders.Takes(branch, left, right), order.Taken.HasFlag(lies));
                Assert.Equal(!BranchOrders.Takes(branch, left, right), order.NotTaken.HasFlag(lies));
            }
        }
        Assert.Equal(branch is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual,
            order.IsEquality);
    }

    [Theory]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.Switch)]
    [InlineData(CilOperation.Return)]
    public void NoOtherInstructionIsATest(CilOperation operation) => Assert.Null(new BranchOrderReader().Read(operation));
}
