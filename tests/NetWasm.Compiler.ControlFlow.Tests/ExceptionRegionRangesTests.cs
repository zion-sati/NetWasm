// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests;

// The sorted ranges answer what a scan over the method's regions answers.
public sealed class ExceptionRegionRangesTests
{
    // Whether a range is a whole protected block or handler holding no other region's start, as a scan of every region
    // says: regions drawn from a few ranges so that several share one, and ranges of no length among them.
    [Fact]
    public void SaysWhetherARangeHoldsNoOtherRegionAsAScanDoes()
    {
        var random = new Random(20261216);
        var answers = new int[2];
        for (var round = 0; round < 2000; round++)
        {
            var pool = Enumerable.Range(0, random.Next(1, 5))
                .Select(_ => (Start: random.Next(30), Length: random.Next(0, 9)))
                .ToArray();
            var regions = Enumerable.Range(0, random.Next(1, 7)).Select(_ =>
            {
                var protectedRange = pool[random.Next(pool.Length)];
                var handler = pool[random.Next(pool.Length)];
                return new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    protectedRange.Start,
                    protectedRange.Length,
                    handler.Start,
                    handler.Length,
                    null,
                    random.Next(5) == 0 ? random.Next(36) : null);
            }).ToImmutableArray();
            var ranges = new ExceptionRegionRanges(regions);

            var others = Enumerable.Range(0, 3).Select(_ => (Start: random.Next(36), Length: random.Next(0, 9)));
            foreach (var (offset, length) in pool.Concat(others))
            {
                var expected = HoldsNoOtherRegion(regions, offset, length);
                Assert.Equal(expected, ranges.HoldsNoOtherRegion(offset, length));
                answers[expected ? 1 : 0]++;
            }
        }

        Assert.True(answers[0] > 1000 && answers[1] > 1000, $"false {answers[0]}, true {answers[1]}");
    }

    // Handlers at 4 to 6, 9 to 12 behind the filter at 7, 14 of no length, and 20 to 21 behind the filter at 18.
    [Theory]
    [InlineData(4, 4, 6)]
    [InlineData(9, 9, 12)]
    [InlineData(7, 9, 12)]
    [InlineData(18, 20, 21)]
    [InlineData(14, 14, 14)]
    public void SaysWhichHandlerAnExceptionReachesAtAnOffset(int offset, int start, int end) =>
        Assert.Equal((start, end), s_ranges.HandlerEnteredAt(offset));

    [Theory]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(21)]
    public void NoHandlerIsReachedWhereNoneAndNoFilterStarts(int offset) => Assert.Null(s_ranges.HandlerEnteredAt(offset));

    private static readonly ExceptionRegionRanges s_ranges = new(
    [
        new(CilExceptionRegionKind.Filter, 0, 4, 20, 1, null, 18),
        new(CilExceptionRegionKind.Filter, 0, 4, 9, 3, null, 7),
        new(CilExceptionRegionKind.Finally, 0, 4, 4, 2, null, null),
        new(CilExceptionRegionKind.Fault, 0, 4, 14, 0, null, null),
    ]);

    private static bool HoldsNoOtherRegion(ImmutableArray<CilExceptionRegion> regions, int offset, int length)
    {
        var end = offset + length;
        var whole = false;
        foreach (var region in regions)
        {
            var asProtected = region.TryOffset == offset && region.TryLength == length;
            var asHandler = region.HandlerOffset == offset && region.HandlerLength == length;
            whole |= asProtected || asHandler;
            if ((!asProtected && Inside(region.TryOffset)) || (!asHandler && Inside(region.HandlerOffset)) ||
                (region.FilterOffset is int filter && Inside(filter)))
            {
                return false;
            }
        }
        return whole;

        bool Inside(int at) => at >= offset && at < end;
    }
}
