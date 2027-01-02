// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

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

    // A type the program names in one way is not there in another.
    [Fact]
    public void AnItemOfAnotherKindIsMissing() =>
        Assert.Equal($"{Method.CanonicalName} adds A, which the program does not have", Find([Adds((2, "A"))], (1, "A")));

    // One reader tells calls the program has functions for, another types it lays out.
    [Fact]
    public void AnItemHeldUnderAnotherNameIsNoObstacle()
    {
        IHeldItemReader[] held = [new Held(Hasher.Hash(6, "Callee")), new Held(Hasher.Hash(1, "Type"))];

        Assert.Null(Find(held, [Adds((6, "Callee"), (1, "Type"))]));
        Assert.Equal($"{Method.CanonicalName} adds Other, which the program does not have", Find(held, [Adds((6, "Callee"), (6, "Other"))]));
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        var finder = new MissingProgramItemFinder(new Items(), Hasher, []);
        var none = FrozenSet<InputFingerprint>.Empty;
        var program = EditedMethodFixtures.Program();
        var metadata = EditedMethodFixtures.Metadata();

        Assert.Throws<ArgumentNullException>("edited", () => finder.Find(null!, none, program, metadata));
        Assert.Throws<ArgumentNullException>("items", () => finder.Find(EditedMethodFixtures.Edited(), null!, program, metadata));
        Assert.Throws<ArgumentNullException>("program", () => finder.Find(EditedMethodFixtures.Edited(), none, null!, metadata));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(EditedMethodFixtures.Edited(), none, program, null!));
        Assert.Throws<ArgumentNullException>("items", () => new MissingProgramItemFinder(null!, Hasher, []));
        Assert.Throws<ArgumentNullException>("hasher", () => new MissingProgramItemFinder(new Items(), null!, []));
        Assert.Throws<ArgumentNullException>("held", () => new MissingProgramItemFinder(new Items(), Hasher, null!));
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

    private static string? Find(ReachableMethodAnalysis[] edited, params (int Kind, string Name)[] program) => Find([], edited, program);

    private static string? Find(IHeldItemReader[] held, ReachableMethodAnalysis[] edited, params (int Kind, string Name)[] items) =>
        new MissingProgramItemFinder(new Items(), Hasher, held).Find(EditedMethodFixtures.Edited(edited), items.Select(static item => Hasher.Hash(item.Kind, item.Name)).ToFrozenSet(),
            EditedMethodFixtures.Program(), EditedMethodFixtures.Metadata());

    private sealed class Held(InputFingerprint item) : IHeldItemReader
    {
        public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program, ProgramMetadataServices metadata) => [item];
    }

    private sealed class Items : IMethodContributionItemReaderFactory, IMethodContributionItemReader
    {
        public IMethodContributionItemReader Create(ITypeRepository types, IFieldRepository fields) => this;

        public void Read(ReachableMethodAnalysis analysis, Action<int, IReadOnlyList<string>> give)
        {
            foreach (var text in analysis.Instructions.Strings) give(text[0] - '0', [text[1..]]);
        }
    }
}
