// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class FlowBoundTypesComparerTests
{
    private static readonly CliTypeIdentity First = CliTypeIdentity.Named(new("Flow"), "Fixtures", "First", false);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(new("Flow"), "Fixtures", "Second", false);
    private static readonly FlowBoundTypesComparer Comparer = FlowBoundTypesComparer.Instance;

    [Fact]
    public void BoundsOfTheSameTypesAreEqualWhateverStoppedTheAnalysis()
    {
        var one = new FlowBound([First, Second], "one") { Followed = true };
        var other = new FlowBound([First, Second], "other");

        Assert.NotEqual(one, other);
        Assert.True(Comparer.Equals(one, other));
        Assert.Equal(Comparer.GetHashCode(one), Comparer.GetHashCode(other));
        Assert.True(Comparer.Equals(new FlowBound([], "one"), new FlowBound([], "other")));
    }

    [Fact]
    public void BoundsOfOtherTypesDiffer()
    {
        var bound = new FlowBound([First], "same");

        Assert.False(Comparer.Equals(bound, new FlowBound([Second], "same")));
        Assert.False(Comparer.Equals(bound, new FlowBound([First, Second], "same")));
        Assert.False(Comparer.Equals(bound, new FlowBound([], "same")));
    }

    [Fact]
    public void ABoundEqualsItselfAndNotNothing()
    {
        var bound = new FlowBound([First], "same");

        Assert.True(Comparer.Equals(bound, bound));
        Assert.True(Comparer.Equals(null, null));
        Assert.False(Comparer.Equals(bound, null));
        Assert.False(Comparer.Equals(null, bound));
        Assert.Throws<ArgumentNullException>(() => Comparer.GetHashCode(null!));
    }
}
