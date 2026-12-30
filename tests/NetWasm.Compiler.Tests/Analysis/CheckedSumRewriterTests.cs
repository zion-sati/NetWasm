// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static LocalValues.LocalValueFixtures;

public sealed class CheckedSumRewriterTests
{
    private const int Sum = 2;

    private static CilMethodBody Body(CilOperation operation) => Ints(new IntegerCode().Arg(0).Arg(1).Op(operation).Op(CilOperation.Return));

    private static CilMethodBody Rewritten(CilMethodBody body, Dictionary<int, IntegerRange?[]> stacks) =>
        new CheckedSumRewriter(Graphs, Stacks, new KnownRanges(stacks)).Rewrite(body);

    [Theory]
    [InlineData(CilOperation.AddChecked, CilOperation.Add, 0, int.MaxValue - 1, 1)]
    [InlineData(CilOperation.AddChecked, CilOperation.Add, int.MinValue + 1, 0, -1)]
    [InlineData(CilOperation.SubtractChecked, CilOperation.Subtract, int.MinValue + 1, 0, 1)]
    public void ASumThatFitsIsAPlainOne(CilOperation operation, CilOperation plain, int low, int high, int other)
    {
        var body = Body(operation);

        // Values below the operands take no part.
        var rewritten = Rewritten(body, new() { [Sum] = [null, new(low, high), new(other, other)] });

        Assert.Equal(plain, rewritten.Instructions[Sum].Operation);
        Assert.Equal(body.Instructions.RemoveAt(Sum), rewritten.Instructions.RemoveAt(Sum));
    }

    [Theory]
    [InlineData(CilOperation.AddChecked, 0, int.MaxValue, 1)]
    [InlineData(CilOperation.AddChecked, int.MinValue, 0, -1)]
    [InlineData(CilOperation.SubtractChecked, int.MinValue, 0, 1)]
    // Without a sign other sums fit, and another operation is not one.
    [InlineData(CilOperation.AddCheckedUnsigned, 0, 1, 1)]
    [InlineData(CilOperation.MultiplyChecked, 0, 1, 1)]
    public void AnyOtherStays(CilOperation operation, int low, int high, int other)
    {
        var body = Body(operation);

        Assert.Same(body, Rewritten(body, new() { [Sum] = [new(low, high), new(other, other)] }));
    }

    [Fact]
    public void ASumOfUnknownValuesStays()
    {
        var body = Body(CilOperation.AddChecked);

        Assert.Same(body, Rewritten(body, new() { [Sum] = [null, new(1, 1)] }));
        Assert.Same(body, Rewritten(body, new() { [Sum] = [new(1, 1), null] }));
        Assert.Same(body, Rewritten(body, []));
    }

    // Each sum fits its own width, and a native integer's width, which the target decides, is not known.
    [Fact]
    public void ASumFitsTheWidthOfItsOperands()
    {
        const long Past = (long)int.MaxValue + 1;
        var wide = Ints(new IntegerCode().Ld8(1).Ld8(2).Op(CilOperation.AddChecked).Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return));
        var mixed = Ints(new IntegerCode().Ld(1).Op(CilOperation.ConvertNativeInt).Ld(2).Op(CilOperation.AddChecked).Op(CilOperation.Pop)
            .Ld(0).Op(CilOperation.Return));
        var otherWay = Ints(new IntegerCode().Ld(1).Ld(2).Op(CilOperation.ConvertNativeInt).Op(CilOperation.AddChecked).Op(CilOperation.Pop)
            .Ld(0).Op(CilOperation.Return));
        var native = Ints(new IntegerCode().Ld(1).Op(CilOperation.ConvertNativeInt).Ld(2).Op(CilOperation.ConvertNativeInt).Op(CilOperation.AddChecked)
            .Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return));

        Assert.Equal(CilOperation.Add, Rewritten(wide, new() { [2] = [new(Past, Past), new(2, 2)] }).Instructions[2].Operation);
        Assert.Same(mixed, Rewritten(mixed, new() { [3] = [new(1, 1), new(2, 2)] }));
        Assert.Same(otherWay, Rewritten(otherWay, new() { [3] = [new(1, 1), new(2, 2)] }));
        Assert.Same(native, Rewritten(native, new() { [4] = [new(1, 1), new(2, 2)] }));
    }

    [Fact]
    public void AMethodWithoutOneIsNotLookedInto()
    {
        var body = Body(CilOperation.Add);
        var ranges = new KnownRanges([]);

        Assert.Same(body, new CheckedSumRewriter(Graphs, Stacks, ranges).Rewrite(body));
        Assert.Equal(0, ranges.Runs);
        Assert.Throws<ArgumentNullException>("body", () => Rewritten(null!, []));
    }
}
