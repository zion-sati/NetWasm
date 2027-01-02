// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The writer's body is kept, its bounds proved again, when each data reference before a loop is proven, or those left
// after one more round without the others are.
public sealed class ArrayAddressInductionRewriterTests
{
    private static readonly CilMethodBody Original = Body([], Op(CilOperation.Nop), Op(CilOperation.Return));
    private static readonly CilMethodBody Written = Body([], Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Return));
    private static readonly CilMethodBody Proved = Body([], Op(CilOperation.Return));

    // A reference at 3, 5 or 8 is proven; the first access of a reference at n is at n * 10.
    public static TheoryData<string, int[]?, int[]?, bool> Cases() => new()
    {
        { "nothing written", null, null, false },
        { "nothing unproven", [], null, true },
        { "every unproven reference proven", [3, 5], null, true },
        { "the others proven without the one that is not", [3, 9, 4], [5, 8], true },
        { "nothing unproven without the one that is not", [3, 9, 4], [], true },
        { "another not proven without the first", [3, 9, 4], [3, 7], false },
        { "nothing written without the one that is not", [3, 9, 4], null, false },
        { "disabled", [3, 5], null, false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void KeepsARewriteWhoseEveryDataReferenceIsProven(string shape, int[]? unproven, int[]? without, bool kept)
    {
        var writer = new Writer(unproven, without);

        var result = new ArrayAddressInductionRewriter(writer, new NonNull(), new Bounds(), shape != "disabled").Rewrite(Original);

        Assert.Same(kept ? Proved : Original, result);
        Assert.Equal(shape == "disabled" ? 0 : unproven?.Contains(9) == true ? 2 : 1, writer.Calls);
    }

    [Fact]
    public void CollaboratorsAndBodyAreRequired()
    {
        var writer = new Writer(null, null);
        var nonNull = new NonNull();
        var bounds = new Bounds();

        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(null!, nonNull, bounds, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(writer, null!, bounds, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(writer, nonNull, null!, true));
        Assert.Throws<ArgumentNullException>(() => new ArrayAddressInductionRewriter(writer, nonNull, bounds, true).Rewrite(null!));
    }

    private sealed class Writer(int[]? unproven, int[]? without) : IArrayAddressInductionWriter
    {
        public int Calls { get; private set; }

        public ArrayAddressInduction? Write(CilMethodBody body, ImmutableHashSet<int> skipped)
        {
            Assert.Same(Original, body);
            Calls++;
            if (!skipped.IsEmpty) Assert.Equal([40, 90], skipped.Order());
            return (skipped.IsEmpty ? unproven : without) is { } references
                ? new(Written, [.. references.Select(static offset => new UnprovenDataReference(offset, offset * 10))])
                : null;
        }
    }

    private sealed class NonNull : INonNullReferenceFinder
    {
        public ImmutableHashSet<int> Find(CilMethodBody body) =>
            ReferenceEquals(body, Written) ? [3, 5, 8] : throw new InvalidOperationException();
    }

    private sealed class Bounds : IArrayBoundsCheckEliminator
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, Written) ? Proved : throw new InvalidOperationException();
    }
}
