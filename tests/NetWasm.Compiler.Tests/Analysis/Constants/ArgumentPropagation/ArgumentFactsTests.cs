// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static PropagationFixtures;

public sealed class ArgumentFactsTests
{
    private static readonly ScalarConstant Text =
        new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false));
    private static readonly ScalarConstant Number =
        new ScalarConstant.ExactObject(CliTypeIdentity.Primitive("int32", CliValueKind.I4, isValueType: true));
    private static readonly ScalarConstant Several = new ScalarConstant.ObjectOfSeveralTypes();
    private static readonly ScalarConstant NotNull = new ScalarConstant.NonNull();

    [Fact]
    public void ObjectsJoinToWhatHoldsOfAllOfThem()
    {
        Assert.Equal([Text], Joined(Text, Text));
        Assert.Equal([Several], Joined(Text, Number));
        Assert.Equal([Several], Joined(Text, Number, Text));
        Assert.Equal([Several], Joined(Text, Number, NotNull));
        Assert.Equal([Several], Joined(NotNull, Several));
        Assert.Equal([NotNull], Joined(Text, NotNull));
        Assert.Equal([NotNull], Joined(NotNull, Text));
    }

    [Fact]
    public void OtherValuesStandBesideAnObject()
    {
        Assert.Equal([new ScalarConstant.Null(), Text], Joined(new ScalarConstant.Null(), Text));
        Assert.Equal([Text, new ScalarConstant.Int32(1)], Joined(Text, new ScalarConstant.Int32(1)));
    }

    [Fact]
    public void JoiningSaysWhetherTheSetNowSaysLess()
    {
        HashSet<ScalarConstant> values = [];

        Assert.True(ArgumentFacts.Join(values, Text));
        Assert.False(ArgumentFacts.Join(values, Text));
        Assert.True(ArgumentFacts.Join(values, NotNull));
        Assert.False(ArgumentFacts.Join(values, Number));
        Assert.True(ArgumentFacts.Join(values, Several));
        Assert.False(ArgumentFacts.Join(values, NotNull));
    }

    [Fact]
    public void AnObjectNotKnownCoversEveryObjectAndAClassOnlyItself()
    {
        Assert.True(ArgumentFacts.Covers(NotNull, Text));
        Assert.True(ArgumentFacts.Covers(Several, NotNull));
        Assert.True(ArgumentFacts.Covers(Text, Text));
        Assert.False(ArgumentFacts.Covers(Text, NotNull));
        Assert.False(ArgumentFacts.Covers(Text, Number));
        Assert.False(ArgumentFacts.Covers(NotNull, new ScalarConstant.Null()));
        Assert.False(ArgumentFacts.Covers(new ScalarConstant.Int32(1), new ScalarConstant.Int32(2)));
    }

    // An object known less of than the one seen is that one, unless it is known to be of several classes.
    [Fact]
    public void AValueWasSeenWhenItIsOneOfThoseSeenOrLessIsKnownOfIt()
    {
        Assert.True(ArgumentFacts.WasSeen([Int(1), Int(2)], Int(2)));
        Assert.False(ArgumentFacts.WasSeen([Int(1), Int(2)], Int(3)));
        Assert.True(ArgumentFacts.WasSeen([NotNull], Text));
        Assert.True(ArgumentFacts.WasSeen([Text], NotNull));
        Assert.False(ArgumentFacts.WasSeen([Text], Several));
        Assert.False(ArgumentFacts.WasSeen([], NotNull));
    }

    [Fact]
    public void WithoutTypesAnObjectIsOnlyNotNull()
    {
        Assert.Equal([new ScalarConstant.Null(), NotNull], ArgumentFacts.WithoutTypes([new ScalarConstant.Null(), Text]));
        Assert.Equal([NotNull], ArgumentFacts.WithoutTypes([Several]));
    }

    private static HashSet<ScalarConstant> Joined(params ScalarConstant[] passed)
    {
        HashSet<ScalarConstant> values = [];
        foreach (var value in passed) ArgumentFacts.Join(values, value);
        return values;
    }
}
