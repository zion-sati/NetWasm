// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

namespace NetWasm.Compiler.Wasm.Tests;

// The shuffle immediates that aarch64's instruction selector lowers to one instruction (dup, ext, zip, uzp, trn, rev)
// are dedicated; any other lane permutation is not, so the constant shuffle emitter swizzles it instead.
public sealed class DedicatedLanePermutationsTests
{
    [Theory]
    [InlineData("5 5 5 5 5 5 5 5 5 5 5 5 5 5 5 5")] // dup of byte lane 5
    [InlineData("6 7 6 7 6 7 6 7 6 7 6 7 6 7 6 7")] // dup of 16-bit lane 3
    [InlineData("4 5 6 7 4 5 6 7 4 5 6 7 4 5 6 7")] // dup of 32-bit lane 1
    [InlineData("8 9 10 11 12 13 14 15 8 9 10 11 12 13 14 15")] // dup of 64-bit lane 1
    [InlineData("0 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15")] // ext 0, the identity
    [InlineData("4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19")] // ext 4
    [InlineData("0 2 4 6 8 10 12 14 16 18 20 22 24 26 28 30")] // uzp1 of bytes
    [InlineData("0 1 4 5 8 9 12 13 16 17 20 21 24 25 28 29")] // uzp1 of 16-bit lanes
    [InlineData("0 1 2 3 8 9 10 11 16 17 18 19 24 25 26 27")] // uzp1 of 32-bit lanes
    [InlineData("0 1 2 3 4 5 6 7 16 17 18 19 20 21 22 23")] // uzp1 of 64-bit lanes
    [InlineData("0 16 1 17 2 18 3 19 4 20 5 21 6 22 7 23")] // zip1 of bytes
    [InlineData("8 9 24 25 10 11 26 27 12 13 28 29 14 15 30 31")] // zip2 of 16-bit lanes
    [InlineData("1 17 3 19 5 21 7 23 9 25 11 27 13 29 15 31")] // trn2 of bytes
    [InlineData("1 0 3 2 5 4 7 6 9 8 11 10 13 12 15 14")] // rev16 of bytes
    [InlineData("6 7 4 5 2 3 0 1 14 15 12 13 10 11 8 9")] // rev64 of 16-bit lanes
    [InlineData("4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11")] // rev64 of 32-bit lanes
    public void ALaneShapeAarch64LowersToOneInstructionIsDedicated(string lanes) =>
        Assert.True(DedicatedLanePermutations.Contains(Bytes(lanes)));

    [Theory]
    [InlineData("14 15 12 13 10 11 8 9 6 7 4 5 2 3 0 1")] // the 16-bit lanes reversed (Span<char>.Reverse)
    [InlineData("15 14 13 12 11 10 9 8 7 6 5 4 3 2 1 0")] // the bytes reversed
    [InlineData("12 13 14 15 8 9 10 11 4 5 6 7 0 1 2 3")] // the 32-bit lanes reversed
    [InlineData("8 9 10 11 12 13 14 15 0 1 2 3 0 1 2 3")] // a sorting network's exchange
    [InlineData("4 5 6 7 8 9 10 11 12 13 14 15 0 1 2 3")] // a rotation written within the first operand
    [InlineData("0 1 2 3 16 16 16 16 8 9 10 11 12 13 14 15")] // a lane of zero among the vector's own
    [InlineData("0 1 2 3 4 5 6 7 24 25 26 27 28 29 30 31")] // the first's low half, the second's upper half
    [InlineData("5 5 5 5 5 5 5 5 5 5 5 5 5 5 5 4")] // a broadcast but for one lane
    public void AnyOtherPermutationIsNotDedicated(string lanes) =>
        Assert.False(DedicatedLanePermutations.Contains(Bytes(lanes)));

    // Every fixed shuffle the SIMD emitters write keeps its dedicated instruction, but for the two-operand halves join,
    // which a swizzle of one vector cannot express.
    [Fact]
    public void TheEmittersFixedShufflesAreDedicated()
    {
        byte[][] fixedShuffles =
        [
            SimdByteShuffles.EvenBytes, SimdByteShuffles.EvenHalfwords, SimdByteShuffles.EvenWords, SimdByteShuffles.OddWords,
            SimdByteShuffles.LowWords, SimdByteShuffles.UpperWords,
        ];
        Assert.All(fixedShuffles, lanes => Assert.True(DedicatedLanePermutations.Contains(lanes)));
        foreach (var name in new[] { "ZipLower", "ZipUpper", "UnzipEven", "UnzipOdd", "ConcatLowerLower",
                     "ConcatUpperLower", "ConcatUpperUpper" })
        {
            foreach (var size in new[] { 1, 2, 4, 8 })
            {
                Assert.True(DedicatedLanePermutations.Contains(SimdByteShuffles.PermutedBytes(name, size)),
                    $"{name} of {size}-byte lanes");
            }
        }
    }

    // A permutation of the vector and itself reads lane i of either operand alike, and of the vector and zero any lane
    // of the second: a dedicated immediate that reads the same bytes stands in for it, and a dedicated one stays itself.
    [Theory]
    [InlineData("8 9 10 11 12 13 14 15 0 1 2 3 4 5 6 7", false, "8 9 10 11 12 13 14 15 16 17 18 19 20 21 22 23")]
    [InlineData("4 5 6 7 8 9 10 11 12 13 14 15 0 1 2 3", false, "4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19")]
    [InlineData("4 5 6 7 8 9 10 11 12 13 14 15 16 16 16 16", true, "4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19")]
    [InlineData("0 16 1 16 2 16 3 16 4 16 5 16 6 16 7 16", true, "0 16 1 17 2 18 3 19 4 20 5 21 6 22 7 23")]
    [InlineData("0 2 4 6 8 10 12 14 0 2 4 6 8 10 12 14", false, "0 2 4 6 8 10 12 14 16 18 20 22 24 26 28 30")]
    [InlineData("4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11", false, "4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11")]
    public void AnEquivalentDedicatedImmediateStandsIn(string lanes, bool secondIsZero, string expected) =>
        Assert.Equal(Bytes(expected), DedicatedLanePermutations.Equivalent(Bytes(lanes), secondIsZero));

    // Reversed 16-bit lanes read no dedicated immediate's bytes from the vector and itself, and a lane of the vector
    // that a dedicated immediate's zero lane would replace is not the same read.
    [Theory]
    [InlineData("14 15 12 13 10 11 8 9 6 7 4 5 2 3 0 1", false)]
    [InlineData("0 1 2 3 16 16 16 16 8 9 10 11 12 13 14 15", true)]
    [InlineData("16 16 16 16 0 1 2 3 4 5 6 7 8 9 10 11", true)]
    public void NoEquivalentLeavesTheSwizzle(string lanes, bool secondIsZero) =>
        Assert.Null(DedicatedLanePermutations.Equivalent(Bytes(lanes), secondIsZero));

    [Fact]
    public void AnImmediateIsSixteenLanes()
    {
        Assert.Throws<ArgumentException>(() => DedicatedLanePermutations.Contains(new byte[8]));
        Assert.Throws<ArgumentException>(() => DedicatedLanePermutations.Equivalent(new byte[8], false));
    }

    private static byte[] Bytes(string lanes) => [.. lanes.Split(' ').Select(byte.Parse)];
}
