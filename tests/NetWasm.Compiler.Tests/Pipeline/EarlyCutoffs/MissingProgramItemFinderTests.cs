// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// An edited method may use what the last full compile's program has, whichever method put it there.
public sealed class MissingProgramItemFinderTests
{
    private static readonly MethodInstanceModel Method = EditedMethodFixtures.Method(0x06000001);
    private static readonly ProgramItemHasher Hasher = new ProgramItemHasher();

    [Fact]
    public void WhatTheProgramHasIsNoObstacle() =>
        Assert.Null(Find([Adds((1, "A"), (2, "B"))], (1, "A"), (2, "B"), (3, "C")));

    [Fact]
    public void AnAnalysisThatCarriesNoItemsIsNotHeldToThem() =>
        Assert.Null(Find([Adds((1, "A")) with { Items = [] }]));

    [Fact]
    public void TheFirstItemTheProgramLacksIsNamed() =>
        Assert.Equal($"{Method.CanonicalName} adds B, which the program does not have",
            Find([Adds((1, "A")), Adds((1, "A"), (1, "B"), (2, "C"))], (1, "A")));

    // By a call or by a delegate made to it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMethodTheFlowDidNotFollowIsNotCalled(bool call)
    {
        var called = EditedMethodFixtures.Method(0x06000002);
        var edited = Adds((1, "A"));
        edited = edited with
        {
            Instructions = call
                ? edited.Instructions with { Methods = [new(CilOperation.Call, called)] }
                : edited.Instructions with { CallableMethods = [called] },
        };

        Assert.Null(Find([edited], (1, "A")));
        Assert.Equal($"{Method.CanonicalName} calls {called.CanonicalName}, which the program's receiver flow did not follow",
            Find([edited], (1, "A"), (ProgramItemKinds.Unfollowed, called.CanonicalName)));
    }

    // A type the program names in one way is not there in another.
    [Fact]
    public void AnItemOfAnotherKindIsMissing() =>
        Assert.Equal($"{Method.CanonicalName} adds A, which the program does not have", Find([Adds((2, "A"))], (1, "A")));

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        var finder = new MissingProgramItemFinder(new Items(), Hasher);

        Assert.Equal("edited", Assert.Throws<ArgumentNullException>(() => finder.Find(null!, FrozenSet<InputFingerprint>.Empty)).ParamName);
        Assert.Equal("program", Assert.Throws<ArgumentNullException>(() => finder.Find([], null!)).ParamName);
        Assert.Equal("items", Assert.Throws<ArgumentNullException>(() => new MissingProgramItemFinder(null!, Hasher)).ParamName);
        Assert.Equal("hasher", Assert.Throws<ArgumentNullException>(() => new MissingProgramItemFinder(new Items(), null!)).ParamName);
    }

    // The strings stand for the kinds and names the reader below gives.
    private static ReachableMethodAnalysis Adds(params (int Kind, string Name)[] items)
    {
        var analysis = EditedMethodFixtures.Analysis(Method);
        return analysis with
        {
            Instructions = analysis.Instructions with { Strings = [.. items.Select(static item => $"{item.Kind}{item.Name}")] },
            Items = [.. items.Select(static item => Hasher.Hash(item.Kind, item.Name))],
        };
    }

    private static string? Find(ReachableMethodAnalysis[] edited, params (int Kind, string Name)[] program) =>
        new MissingProgramItemFinder(new Items(), Hasher).Find(edited,
            program.Select(static item => Hasher.Hash(item.Kind, item.Name)).ToFrozenSet());

    private sealed class Items : IMethodContributionItemReader
    {
        public void Read(ReachableMethodAnalysis analysis, Action<int, IReadOnlyList<string>> give)
        {
            foreach (var text in analysis.Instructions.Strings) give(text[0] - '0', [text[1..]]);
        }
    }
}
