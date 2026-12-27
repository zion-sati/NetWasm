// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class SlotSumReaderTests
{
    private static SlotSum? Read(CilOperation operation, CliValueKind kind, params RangeValue[] stack) =>
        new SlotSumReader().Read(operation, Stack(stack), kind);

    [Fact]
    public void ReadsASlotPlusOrMinusAConstant()
    {
        Assert.Equal(new SlotSum(2, 3), Read(CilOperation.Add, CliValueKind.I4, Value(0, 9, slot: 2), Value(3, 3)));
        Assert.Equal(new SlotSum(2, -3), Read(CilOperation.Subtract, CliValueKind.I4, Value(0, 9, slot: 2), Value(3, 3)));
    }

    // One value more and the sum could wrap, and then a small sum would say that the slot is small.
    [Theory]
    [InlineData(CilOperation.Add, 0, int.MaxValue - 3, true)]
    [InlineData(CilOperation.Add, 0, int.MaxValue - 2, false)]
    [InlineData(CilOperation.Subtract, int.MinValue + 3, 0, true)]
    [InlineData(CilOperation.Subtract, int.MinValue + 2, 0, false)]
    public void ReadsNoSumThatMayWrap(CilOperation operation, long low, long high, bool read)
    {
        Assert.Equal(read, Read(operation, CliValueKind.I4, Value(low, high, slot: 0), Value(3, 3)) is not null);
        Assert.NotNull(Read(operation, CliValueKind.I8, Value(low, high, slot: 0), Value(3, 3)));
    }

    [Fact]
    public void ReadsNoneWhereSumsAreLeftOut() =>
        Assert.Null(NoSlotSums.Instance.Read(CilOperation.Add, Stack(Value(0, 9, slot: 2), Value(3, 3)), CliValueKind.I4));

    [Fact]
    public void ReadsNothingElse()
    {
        var (slot, constant) = (Value(0, 9, slot: 0), Value(3, 3));

        Assert.Null(Read(CilOperation.Multiply, CliValueKind.I4, slot, constant));
        Assert.Null(Read(CilOperation.Add, CliValueKind.F8, slot, constant));
        Assert.Null(Read(CilOperation.Add, CliValueKind.I4, constant));
        Assert.Null(Read(CilOperation.Add, CliValueKind.I4, Value(0, 9), constant));
        Assert.Null(Read(CilOperation.Add, CliValueKind.I4, new(null, 0), constant));
        Assert.Null(Read(CilOperation.Add, CliValueKind.I4, slot, new(null, -1)));
        Assert.Null(Read(CilOperation.Add, CliValueKind.I4, slot, Value(3, 4)));
    }
}
