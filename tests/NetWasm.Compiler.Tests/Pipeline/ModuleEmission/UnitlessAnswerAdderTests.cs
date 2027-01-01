// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class UnitlessAnswerAdderTests
{
    private static readonly StringLayout s_held = new(72, 4, 80), s_other = new(96, 4, 104);

    [Fact]
    public void WhatTheMethodsAskedIsAnsweredBesideTheLayouts()
    {
        var layouts = new UnitlessAnswerAdder().Add(UnitKeptLayouts.None, [[Asked(UnitQueryKind.StringLayout, "held", s_held)]]);

        var answers = Answers(new UnitlessAnswerAdder().Add(layouts,
        [
            [Asked(UnitQueryKind.StringLayout, "held", s_other), Asked(UnitQueryKind.StackTraceDirectMethodId, "App:0x06000003", new UnitLookup<int>(true, 7))],
            [Asked(UnitQueryKind.StackTraceDirectMethodId, "App:0x06000003", new UnitLookup<int>(true, 7)), Asked(UnitQueryKind.AllocatingMethod, "App:0x06000004", null)],
        ]));

        // A layout is what the compile laid out, whatever else says.
        Assert.Equal(s_held, answers.Get<StringLayout>(UnitQueryKind.StringLayout, "held"));
        Assert.Equal(new UnitLookup<int>(true, 7), answers.Get<UnitLookup<int>>(UnitQueryKind.StackTraceDirectMethodId, "App:0x06000003"));
        // An answer that no store can hold stays unknown.
        Assert.False(answers.Holds(UnitQueryKind.AllocatingMethod, "App:0x06000004"));
        Assert.Equal(2, new UnitlessAnswerAdder().Add(layouts, [[Asked(UnitQueryKind.StringLayout, "other", s_other)]]).Answers.Count);
        Assert.Single(layouts.Answers);
    }

    // The end of a site's answer is a list that many sites share, encoded apart from the rest.
    [Fact]
    public void AnAnswerIsKeptWithTheListItShares()
    {
        const string Key = "App:0x06000003@00000004";
        ImmutableArray<CliTypeIdentity> matches = [CliTypeIdentity.Named(ValidationTestData.Assembly, "", "First", false), CliTypeIdentity.Named(ValidationTestData.Assembly, "", "Second", false)];
        var site = new UnitLookup<TypeTestSiteModel>(true, new("App:0x06000003", 4, matches[0], matches));
        Assert.False(UnitAnswerCodec.Encode(UnitQueryKind.TypeTestSite, Key, site)!.Value.Tail.IsEmpty);

        var answers = Answers(new UnitlessAnswerAdder().Add(UnitKeptLayouts.None, [[Asked(UnitQueryKind.TypeTestSite, Key, site)]]));

        Assert.Equal(matches, answers.Get<UnitLookup<TypeTestSiteModel>>(UnitQueryKind.TypeTestSite, Key).Value!.MatchingTypes);
    }

    [Fact]
    public void NeedsItsArguments()
    {
        Assert.Throws<ArgumentNullException>("layouts", () => new UnitlessAnswerAdder().Add(null!, []));
        Assert.Throws<ArgumentNullException>("asked", () => new UnitlessAnswerAdder().Add(UnitKeptLayouts.None, null!));
    }

    private static UnitDependency Asked(UnitQueryKind kind, string key, object? value) => new(kind, key, default) { Value = value };

    private static UnitAnswers Answers(UnitKeptLayouts kept) => UnitAnswers.Over(UnitStore.Empty, ValidationTestData.Methods(), ValidationTestData.Fields(), kept);
}
