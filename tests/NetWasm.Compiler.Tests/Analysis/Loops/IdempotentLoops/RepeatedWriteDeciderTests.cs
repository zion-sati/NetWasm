// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.IdempotentLoops;

public sealed class RepeatedWriteDeciderTests
{
    private static readonly BlockWriteEffects Copy = Effects([1], [2], [3, 4]);

    private static CilBuilder Addresses(CilBuilder code) =>
        code.Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocalAddress, 2);

    [Fact]
    public void BlocksTheBodyOnlyWritesRepeat()
    {
        Assert.True(Decide(Addresses, Copy));
        Assert.True(Decide(code => Addresses(code).Local(CilOperation.LoadLocal, 4).Local(CilOperation.StoreLocal, 3), Copy));
    }

    [Fact]
    public void AnAddressTakenForSomethingElseMayChangeThem() => Assert.False(Decide(Addresses, Effects([1], [2], [3])));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ABlockTheBodyStoresDoesNotRepeat(int block) =>
        Assert.False(Decide(code => Addresses(code).Local(CilOperation.StoreLocal, block), Copy));

    // The source, which nothing writes, may be read as a value.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void AWrittenBlockIsNotReadAsAValue(int block, bool expected) =>
        Assert.Equal(expected, Decide(code => Addresses(code).Local(CilOperation.LoadLocal, block), Copy));

    [Fact]
    public void ABlockCopiedFromAWrittenOneDoesNotRepeat() => Assert.False(Decide(Addresses, Effects([1, 2], [2], [3, 4])));

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    [InlineData(-1, false)]
    public void OnlyValueTypeLocalsAreWritten(int destination, bool expected) =>
        Assert.Equal(expected, Decide(code => code.Op(CilOperation.Nop), Effects([destination], [], [])));

    [Fact]
    public void ABodyAndItsEffectsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("body", () => new RepeatedWriteDecider().WritesTheSame(null!, default, Copy));
        Assert.Throws<ArgumentNullException>("effects",
            () => new RepeatedWriteDecider().WritesTheSame(IdempotentLoopFixture.Body(code => code), default, null!));
    }

    private static BlockWriteEffects Effects(int[] destinations, int[] sources, int[] addresses) =>
        new(destinations.ToHashSet(), sources.ToHashSet(), addresses.ToHashSet());

    private static bool Decide(Func<CilBuilder, CilBuilder> write, BlockWriteEffects effects)
    {
        var (body, loop) = IdempotentLoopFixture.Counted(write);
        return new RepeatedWriteDecider().WritesTheSame(body, loop, effects);
    }
}
