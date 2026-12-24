// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class IterationBoundsProverTests
{
    private readonly IterationBoundsProver _prover = new();
    private static readonly LoopFacts Arrays = Facts((1, 16), (2, 8));

    private static CilInstruction[] Array(int local) => [Local(CilOperation.LoadLocal, local)];

    private static CilInstruction[] LengthOf(int local) =>
    [
        Local(CilOperation.LoadLocal, local), At(0, CilOperation.LoadArrayLength), At(0, CilOperation.ConvertInt32),
    ];

    [Theory]
    [InlineData(10, 0, true)]
    [InlineData(16, 15, true)]
    [InlineData(17, 0, false)]
    [InlineData(10, 10, false)]
    [InlineData(10, -1, false)]
    public void ProvesAConstantEndWithinTheArray(int end, int start, bool proved) =>
        Assert.Equal(proved, _prover.Prove(Arrays, start, [Constant(end)], Array(1)));

    [Fact]
    public void DeclinesACounterWithNoKnownStart() =>
        Assert.False(_prover.Prove(Arrays, null, [Constant(10)], Array(1)));

    [Fact]
    public void ProvesAnEndThatIsAKnownArraysLength() =>
        Assert.True(_prover.Prove(Arrays, 0, LengthOf(2), [.. Array(2), .. Array(1)]));

    [Fact]
    public void DeclinesAnArrayShorterThanTheEnd() =>
        Assert.False(_prover.Prove(Arrays, 0, LengthOf(1), [.. Array(1), .. Array(2)]));

    [Fact]
    public void DeclinesTheLengthOfAnArrayOfUnknownLength() =>
        Assert.False(_prover.Prove(Arrays, 0, LengthOf(3), Array(1)));

    [Fact]
    public void DeclinesAnEndThatIsNotKnown()
    {
        Assert.False(_prover.Prove(Arrays, 0, Array(1), Array(1)));
        Assert.False(_prover.Prove(Arrays, 0, [Local(CilOperation.LoadArgument, 0)], Array(1)));
    }

    [Fact]
    public void DeclinesAnArrayThatIsNotALocalOfKnownLength()
    {
        Assert.False(_prover.Prove(Arrays, 0, [Constant(1)], [Local(CilOperation.LoadArgument, 1)]));
        Assert.False(_prover.Prove(Arrays, 0, [Constant(1)], Array(3)));
    }
}
