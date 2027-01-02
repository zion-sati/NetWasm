// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.CalleeAnswers;

namespace NetWasm.Compiler.Tests.Analysis.CalleeAnswers;

public sealed class SpreadingAnswerReaderTests
{
    [Fact]
    public void AYesReachesEveryQuestionThatPassesOnToIt()
    {
        var reader = new SpreadingAnswerReader<int>(new Own(new() { [1] = [2, 3], [2] = [4], [3] = [], [4] = null, [5] = [3] }));

        Assert.Equal([true, true, false, true, false], Enumerable.Range(1, 5).Select(reader.Read));
    }

    // Each of three questions passes on to the next and the last to the first.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QuestionsThatPassOnToOneAnotherAnswerTheSameInAnyOrder(bool affirmed) => Assert.All(Enumerable.Range(0, 3), start =>
    {
        var reader = new SpreadingAnswerReader<int>(new Own(new() { [0] = [1], [1] = [2], [2] = affirmed ? [0, 3] : [0], [3] = null }));
        Assert.All(Enumerable.Range(0, 3), step => Assert.Equal(affirmed, reader.Read((start + step) % 3)));
    });

    [Fact]
    public void AQuestionIsAskedOnce()
    {
        var own = new Own(new() { [1] = [2, 2], [2] = null, [3] = [1, 4], [4] = [], [5] = [4] });
        var reader = new SpreadingAnswerReader<int>(own);

        Assert.True(reader.Read(1));
        Assert.True(reader.Read(1));
        Assert.True(reader.Read(3));
        Assert.False(reader.Read(5));
        Assert.Equal([1, 2, 3, 4, 5], own.Asked.Order());
    }

    [Fact]
    public void RejectsMissingInputs() => Assert.Throws<ArgumentNullException>(() => new SpreadingAnswerReader<int>(null!));

    private sealed class Own(Dictionary<int, ImmutableArray<int>?> answers) : IOwnAnswerReader<int>
    {
        internal List<int> Asked { get; } = [];

        public ImmutableArray<int>? Read(int question)
        {
            Asked.Add(question);
            return answers[question];
        }
    }
}
