// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class MissingMethodFinderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Callee = Method(0x06000002);
    private static readonly MethodInstanceModel Other = Method(0x06000003);
    private static readonly InputFingerprint New = new(1, 1);

    [Fact]
    public void ACalledMethodWithoutAFunctionIsMissingOnce() =>
        Assert.Equal([new(Callee.Definition.Key), new(Other.Definition.Key)], Find([Callee, Other, Callee]));

    [Fact]
    public void AnInstantiationWithoutAFunctionIsMissing()
    {
        var generic = Instantiation(0x06000003);

        Assert.Equal([new(generic.Definition.Key, generic)], Find([generic, generic]));
        Assert.Empty(Find([generic], programs: [Caller, generic]));
    }

    [Fact]
    public void WhatTheProgramHasIsNotMissing()
    {
        Assert.Empty(Find([Callee], programs: [Caller, Callee]));
        Assert.Empty(Find([Callee], items: [CalledMethods.ItemOf(Callee)]));
    }

    [Fact]
    public void AMethodThatCannotBeGivenAFunctionIsLeftOut() =>
        Assert.Equal([new(Other.Definition.Key)], Find([Callee, Other], unfit: Callee));

    // Its module initializer would have to run first.
    [Fact]
    public void AMethodOfAnAssemblyTheProgramNeverReachedIsLeftOut() => Assert.Empty(Find([Callee], programs: []));

    // An ordinary build's analyses have no items, and an edit that adds none calls nothing new.
    [Fact]
    public void ACallerThatAddsNothingNewIsNotRead()
    {
        Assert.Empty(new MissingMethodFinder(new Unread(), new Appendable(null)).Find(
            Edited(EditedMethodFixtures.Analysis(Caller), EditedMethodFixtures.Analysis(Caller) with { Items = [New] }), Program(), Items(New), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new MissingMethodFinder(new Unread(), new Appendable(null));

        Assert.Throws<ArgumentNullException>("callers", () => finder.Find(null!, Program(), Items(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => finder.Find(Edited(), null!, Items(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("items", () => finder.Find(Edited(), Program(), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), Program(), Items(), null!));
        Assert.Throws<ArgumentNullException>("calls", () => new MissingMethodFinder(null!, new Appendable(null)));
        Assert.Throws<ArgumentNullException>("appendable", () => new MissingMethodFinder(new Unread(), null!));
    }

    private static FrozenSet<InputFingerprint> Items(params InputFingerprint[] items) => items.ToFrozenSet();

    private static ImmutableArray<WrittenMethod> Find(MethodInstanceModel[] callees, MethodInstanceModel[]? programs = null,
        InputFingerprint[]? items = null, MethodInstanceModel? unfit = null) =>
        new MissingMethodFinder(new CalledMethods(callees), new Appendable(unfit)).Find(Edited(EditedMethodFixtures.Analysis(Caller) with { Items = [New] }),
            Program(programs ?? [Caller]), Items(items ?? []), EditedMethodFixtures.Metadata());

    private sealed class Appendable(MethodInstanceModel? unfit) : IAppendableMethodClassifier
    {
        public bool IsAppendable(MethodDefinitionModel method, MethodInstanceModel? constructed, ProgramMetadataServices metadata) => method != unfit?.Definition;
    }

    private sealed class Unread : ICalledMethodReader
    {
        public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, IMethodRepository methods) =>
            throw new InvalidOperationException("The caller's calls were read.");
    }
}
