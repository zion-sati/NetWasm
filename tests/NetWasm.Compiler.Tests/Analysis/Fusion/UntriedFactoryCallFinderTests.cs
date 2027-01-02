// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class UntriedFactoryCallFinderTests
{
    private static readonly CilMethodBody Code = Body(new CilBuilder().Return());

    // A call joined to one of a wider kind is another group, as Skip's over Where's.
    [Fact]
    public void OnlyTheGroupsTheOtherFinderHasNotAreFound()
    {
        var finder = new UntriedFactoryCallFinder(new Groups([[1], [4, 9], [12]]), new Groups([[4], [12]]));

        Assert.Equal([[1], [4, 9]], finder.Find(Code).Select(static group => group.Order().ToArray()));
    }

    [Fact]
    public void ABodyWithNoCallsIsReadOnce() => Assert.Empty(new UntriedFactoryCallFinder(new Groups([]), new Unread()).Find(Code));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new UntriedFactoryCallFinder(null!, new Unread()));
        Assert.Throws<ArgumentNullException>(() => new UntriedFactoryCallFinder(new Unread(), null!));
        Assert.Throws<ArgumentNullException>(() => new UntriedFactoryCallFinder(new Unread(), new Unread()).Find(null!));
    }

    private sealed class Groups(int[][] groups) : IObjectFactoryCallFinder
    {
        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body) => [.. groups.Select(static group => group.ToImmutableHashSet())];
    }

    private sealed class Unread : IObjectFactoryCallFinder
    {
        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body) => throw new InvalidOperationException("The body was read.");
    }
}
