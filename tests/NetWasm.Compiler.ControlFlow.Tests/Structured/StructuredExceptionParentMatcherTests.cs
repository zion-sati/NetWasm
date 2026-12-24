// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// A group's parent is the group whose code holds it, or another form of that group: a copy that shares its try range.
public sealed class StructuredExceptionParentMatcherTests
{
    private readonly StructuredExceptionParentMatcher _matcher = new();

    // Groups 0 and 1 share a try range; group 2's is longer and group 3's starts later.
    private static StructuredMethod Groups()
    {
        var method = Method();
        return With(method, Group(method, id: 0), Group(method, id: 1), Group(method, id: 2) with { TryLength = 2 },
            Group(method, id: 3) with { TryOffset = 1 });
    }

    [Fact]
    public void RejectsAMissingMethod() => Assert.Throws<ArgumentNullException>(() => _matcher.Matches(null, null, null!));

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(9, 9)]
    public void TheSameParentMatches(int? parent, int? expected) =>
        Assert.True(_matcher.Matches(Id(parent), Id(expected), Groups()));

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0, null)]
    public void ANamedParentWhereNoneIsExpectedOrTheReverseDoesNotMatch(int? parent, int? expected) =>
        Assert.False(_matcher.Matches(Id(parent), Id(expected), Groups()));

    [Fact]
    public void AnotherFormOfTheHoldingGroupMatches() => Assert.True(_matcher.Matches(new(1), new(0), Groups()));

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void AGroupOfAnotherTryRangeDoesNotMatch(int parent) => Assert.False(_matcher.Matches(new(parent), new(0), Groups()));

    [Theory]
    [InlineData(9, 0)]
    [InlineData(0, 9)]
    public void AGroupThatIsUnknownDoesNotMatch(int parent, int expected) =>
        Assert.False(_matcher.Matches(new(parent), new(expected), Groups()));

    private static StructuredExceptionGroupId? Id(int? value) => value is { } id ? new(id) : null;
}
