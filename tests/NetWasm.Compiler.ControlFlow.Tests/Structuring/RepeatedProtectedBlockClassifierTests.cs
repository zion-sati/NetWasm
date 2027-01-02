// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class RepeatedProtectedBlockClassifierTests
{
    private static readonly StructuredExceptionGroupDraft Last = DraftOf(Group(Finally(9, 1)));

    private static StructuredSequenceDraft Many => Code(Last, Last, Last, Last, Last);

    [Fact]
    public void AMethodWithoutProtectedBlocksRepeatsNone() => Assert.False(Repeats(StructuredSequenceDraft.Empty));

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void AProtectedBlockMayStandTwice(int times, bool repeated) =>
        Assert.Equal(repeated, Repeats(Code([.. Enumerable.Repeat(Last, times)])));

    // Each stands in both ways on from the one before it: 1, 2, 4 and 8 times.
    [Fact]
    public void TheBlocksInAContinuationStandWhereverItDoes()
    {
        var first = Last;
        for (var start = 3; start > 0; start--) first = Continued(start, Code(first), Code(first));

        Assert.True(Repeats(Code(first)));
    }

    [Fact]
    public void AContinuationThatFollowsItsBlockOrGoesThroughADispatcherHasNoCodeWithIt()
    {
        var region = new StructuredExceptionRegionDraft(Continued(1, Many), null);

        Assert.True(Repeats(new([region])));
        Assert.False(Repeats(new([region with { FallthroughContinuationIndex = 0 }])));
        Assert.False(Repeats(new([region with { DispatcherContinuations = [0] }])));
    }

    [Fact]
    public void EveryPartOfAProtectedBlockIsCounted()
    {
        var group = DraftOf(Group(Finally(1, 1)));

        Assert.True(Repeats(Code(group with { ProtectedParts = [new StructuredExceptionCodeDraft(Many)] })));
        Assert.True(Repeats(Code(group with
        {
            ProtectedParts = [.. Enumerable.Repeat(new StructuredNestedExceptionGroupDraft(Last), 5)],
        })));
        Assert.True(Repeats(Code(group with { Clauses = [new(Finally(1, 1), Many, null)] })));
        Assert.True(Repeats(Code(group with { Clauses = [new(Finally(1, 1), StructuredSequenceDraft.Empty, Many)] })));
        Assert.True(Repeats(Code(group with { ContinuationDispatcher = new(null, [], [new(0, Many)]) })));
    }

    [Fact]
    public void ALongRowIsCounted()
    {
        var first = Last;
        for (var start = 5000; start > 0; start--) first = Continued(start, Code(first));

        Assert.False(Repeats(Code(first)));
    }

    [Fact]
    public void ALayoutIsRequired() =>
        Assert.Throws<ArgumentNullException>("layout", () => new RepeatedProtectedBlockClassifier().Classify(null!));

    private static bool Repeats(StructuredSequenceDraft body) => new RepeatedProtectedBlockClassifier().Classify(new(body, []));

    private static StructuredSequenceDraft Code(params StructuredExceptionGroupDraft[] groups) =>
        new([.. groups.Select(StructuredRegionDraft (group) => new StructuredExceptionRegionDraft(group, null))]);

    private static StructuredExceptionGroupDraft Continued(int start, params StructuredSequenceDraft[] continuations) =>
        new(start, 1, [], [], [.. continuations.Select(body => new StructuredExceptionContinuationDraft(0, body))]);
}
