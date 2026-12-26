// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RunningMethodFinderTests
{
    private static readonly MethodInstanceModel Reached = Method(0x06000001);
    private static readonly MethodInstanceModel Generic = Instantiation(0x06000002);
    private static readonly MethodInstanceModel Other = Generic with { MethodArguments = [CliTypeIdentity.SzArray(Generic.DeclaringType)] };
    private static readonly MethodInstanceModel Unreached = Method(0x06000003);

    [Fact]
    public void AnEditedMethodIsItsOwnWhenTheProgramReachesIt() => Assert.Equal([new(Reached.Definition.Key)],
        Find([Reached], Kept(null, [])));

    // Its callers may hold what it does, so it is not one whose edit changes nothing.
    [Fact]
    public void AnEditedMethodTheProgramDoesNotHaveIsAnObstacle()
    {
        Assert.False(Finding([Reached, Unreached], Kept(null, [])).Holds(out _, out var obstacle));
        Assert.EndsWith(" is no method of the program's own, and its callers may hold what it does", obstacle);
    }

    [Fact]
    public void AnEditedGenericMethodIsAllItsInstantiations() => Assert.Equal([Generic.CanonicalName, Other.CanonicalName],
        Find([Generic], Kept(null, [Generic, Other])).Select(static method => method.Constructed!.CanonicalName));

    // The last full compile's facts know nothing of what the edits since added.
    [Fact]
    public void WhatEarlierEditsAddedCounts()
    {
        var ledger = new PatchLedger(0, 0, 1, 13, 20)
        {
            Functions = [new(CompiledMethodKey.Of(Unreached), 10), new(CompiledMethodKey.Of(Other), 11, UnitMethodInstanceCodec.Encode(Other).Encoding)],
        };

        Assert.Equal([new(Unreached.Definition.Key), CompiledMethodKey.Of(Generic), CompiledMethodKey.Of(Other)],
            Find([Unreached, Generic], Kept(ledger, [Generic])).Select(static method => method.Key));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new RunningMethodFinder();

        Assert.Throws<ArgumentNullException>("edited", () => finder.Find(null!, Kept(null, []), CompilationInputs.Empty, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find([], null!, CompilationInputs.Empty, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("previous", () => finder.Find([], Kept(null, []), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find([], Kept(null, []), CompilationInputs.Empty, null!));
    }

    private static WrittenMethod[] Find(MethodInstanceModel[] edited, KeptCompilation kept)
    {
        Assert.True(Finding(edited, kept).Holds(out var found, out _));
        return found!;
    }

    private static CutoffFinding<WrittenMethod[]> Finding(MethodInstanceModel[] edited, KeptCompilation kept) => new RunningMethodFinder().Find(
        [.. edited.Select(static method => method.Definition.Key)], kept,
        CompilationInputs.Empty with
        {
            Contributions = new Dictionary<string, MethodContributionRecord>
            {
                [Reached.CanonicalName] = new(App.Name, Reached.Definition.Key.MetadataToken, new(1, 1)),
            }.ToFrozenDictionary(),
        }, EditedMethodFixtures.Metadata(methods: new Methods()));

    private static KeptCompilation Kept(PatchLedger? ledger, MethodInstanceModel[] instances) => new(new([], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = ledger },
        new(null!, null!, Program(Reached) with { PatchableInstances = [.. instances.Select(UnitMethodInstanceCodec.Encode)] }),
        new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => Instantiation(key.MetadataToken).Definition;
    }
}
