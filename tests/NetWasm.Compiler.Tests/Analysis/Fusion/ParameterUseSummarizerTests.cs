// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ParameterUseSummarizerTests
{
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private static readonly MethodInstanceModel Close = Method(2, "Close", isStatic: false, Pair);
    private static readonly MethodInstanceModel Self = Method(3, "Self", isStatic: false, Pair);
    private readonly Uses _uses = new();
    private readonly ParameterUseSummarizer _summarizer;

    public ParameterUseSummarizerTests() => _summarizer = new(_uses);

    private static ObjectArgumentUse Field(int load) => new(ObjectArgumentUseKind.Field, load);

    private static ObjectArgumentUse Pass(int load, MethodInstanceModel method, int argument = 0) =>
        new(ObjectArgumentUseKind.Passed, load, new(load + 1, method, argument));

    [Fact]
    public void ACalleeThatUsesOnlyTheFieldsPassesTheObjectNowhere()
    {
        _uses.Add(Next, 0, Field(0), new(ObjectArgumentUseKind.Looked, 3));

        var summary = _summarizer.Summarize(Next, 0, Pair)!;

        Assert.False(summary.Returns);
        Assert.Empty(summary.Calls);
    }

    [Fact]
    public void TheCallsTheObjectIsPassedToAreGiven()
    {
        _uses.Add(Next, 0, Field(0), Pass(4, Close), Pass(8, Close, 1));
        _uses.Add(Close, 0, Field(0));
        _uses.Add(Close, 1);

        Assert.Equal([new ObjectCall(5, Close, 0), new ObjectCall(9, Close, 1)], _summarizer.Summarize(Next, 0, Pair)!.Calls);
    }

    [Fact]
    public void ACalleeMayReturnTheObject()
    {
        _uses.Add(Self, 0, Field(0), new(ObjectArgumentUseKind.Returned, 2));

        Assert.True(_summarizer.Summarize(Self, 0, Pair)!.Returns);
    }

    // What the callee does with the result is not followed.
    [Fact]
    public void ACalleeThatPassesTheObjectToOneThatReturnsItIsRefused()
    {
        _uses.Add(Next, 0, Pass(0, Self));
        _uses.Add(Self, 0, new ObjectArgumentUse(ObjectArgumentUseKind.Returned, 0));

        Assert.Null(_summarizer.Summarize(Next, 0, Pair));
    }

    [Fact]
    public void AnUnknownUseRefusesEveryCalleeOnTheWayToIt()
    {
        _uses.Add(Next, 0, Field(0), Pass(4, Close));

        Assert.Null(_summarizer.Summarize(Next, 0, Pair));
        Assert.Null(_summarizer.Summarize(Close, 0, Pair));
    }

    // Asked from either end of the cycle, first or after the other was.
    [Fact]
    public void CalleesThatReachEachOtherAreRefused()
    {
        _uses.Add(Next, 0, Pass(0, Close));
        _uses.Add(Close, 0, Pass(0, Next));
        _uses.Add(Self, 0, Pass(0, Self));

        Assert.Null(_summarizer.Summarize(Next, 0, Pair));
        Assert.Null(_summarizer.Summarize(Close, 0, Pair));
        Assert.Null(_summarizer.Summarize(Self, 0, Pair));
    }

    // Two calls of one callee are no cycle.
    [Fact]
    public void ACalleeReachedTwiceIsReadOnce()
    {
        _uses.Add(Next, 0, Pass(0, Close), Pass(2, Close));
        _uses.Add(Close, 0, Field(0));

        Assert.NotNull(_summarizer.Summarize(Next, 0, Pair));
        Assert.NotNull(_summarizer.Summarize(Next, 0, Pair));
        Assert.Equal(2, _uses.Reads);
    }

    [Fact]
    public void AnswersAreKeptByArgumentAndType()
    {
        _uses.Add(Next, 0, Field(0));

        Assert.NotNull(_summarizer.Summarize(Next, 0, Pair));
        Assert.Null(_summarizer.Summarize(Next, 1, Pair));
        Assert.Null(_summarizer.Summarize(Next, 0, Other));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ParameterUseSummarizer(null!));
        Assert.Throws<ArgumentNullException>(() => _summarizer.Summarize(null!, 0, Pair));
        Assert.Throws<ArgumentNullException>(() => _summarizer.Summarize(Next, 0, null!));
    }

    // The uses given of an argument that holds a Pair, and an unknown one of any other.
    private sealed class Uses : IObjectArgumentUseReader
    {
        private readonly Dictionary<(string, int), ImmutableArray<ObjectArgumentUse>> _known = [];

        public int Reads { get; private set; }

        public void Add(MethodInstanceModel method, int argument, params ObjectArgumentUse[] uses) =>
            _known.Add((method.CanonicalName, argument), [.. uses]);

        public ImmutableArray<ObjectArgumentUse> Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType)
        {
            Reads++;
            return exactType == Pair ? _known.GetValueOrDefault((method.CanonicalName, argument)) : default;
        }
    }
}
