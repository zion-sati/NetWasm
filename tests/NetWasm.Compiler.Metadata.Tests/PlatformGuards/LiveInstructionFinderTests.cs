// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.PlatformGuards;
using static NetWasm.Compiler.Metadata.Tests.PlatformGuards.PlatformImages;

namespace NetWasm.Compiler.Metadata.Tests.PlatformGuards;

public sealed class LiveInstructionFinderTests
{
    private static readonly ImmutableArray<RawCilInstruction> Raw =
        [.. Enumerable.Range(0, 8).Select(static offset => new RawCilInstruction(offset, OpCodes.Nop, null))];

    private static ImmutableHashSet<int>? Find(Dictionary<int, int[]> successors, params ExceptionRegion[] regions) =>
        new LiveInstructionFinder(new Successors(successors)).Find(Raw, [.. regions], ImmutableDictionary<int, int>.Empty);

    [Fact]
    public void TheEntrysSuccessorsAreLive() =>
        Assert.Equal([0, 2, 4], Find(new() { [0] = [2, 4], [2] = [4] })!.Order().ToArray());

    [Fact]
    public void ATargetThatIsNoInstructionLeavesNothingFound() => Assert.Null(Find(new() { [0] = [9] }));

    // The live code in an inner try brings its handler and, through its parent, the outer one's handler and filter; a
    // try the live code never enters brings nothing.
    [Fact]
    public void LiveCodeInANestedTryBringsEveryEnclosingHandler()
    {
        var live = Find(new() { [0] = [1] },
            Region(ExceptionRegionKind.Catch, 1, 1, 3, 1),
            Region(ExceptionRegionKind.Filter, 0, 3, 5, 1, filter: 4),
            Region(ExceptionRegionKind.Catch, 6, 1, 7, 1));

        Assert.Equal([0, 1, 3, 4, 5], live!.Order().ToArray());
    }

    // Tries that overlap without nesting (invalid IL a later stage rejects) are found per instruction.
    [Fact]
    public void LiveCodeInTriesThatOverlapWithoutNestingBringsEachHandler()
    {
        var live = Find(new() { [0] = [2] },
            Region(ExceptionRegionKind.Catch, 0, 2, 5, 1),
            Region(ExceptionRegionKind.Filter, 1, 3, 6, 1, filter: 7));

        Assert.Equal([0, 2, 5, 6, 7], live!.Order().ToArray());
    }

    [Fact]
    public void TheResolverIsRequired() =>
        Assert.Throws<ArgumentNullException>("successors", () => new LiveInstructionFinder(null!));

    private sealed class Successors(Dictionary<int, int[]> successors) : IGuardedSuccessorResolver
    {
        public ImmutableArray<int> Resolve(ImmutableArray<RawCilInstruction> raw, int index,
            IReadOnlyDictionary<int, int> branches) =>
            successors.TryGetValue(raw[index].Offset, out var next) ? [.. next] : [];
    }
}
