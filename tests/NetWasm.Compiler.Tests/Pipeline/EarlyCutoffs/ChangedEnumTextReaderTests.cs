// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ChangedEnumTextReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("public enum Mood { One } public enum Still { One } public class Shape { } public class Outer<T> { public enum Kind { One } }");

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AnEnumWithOtherMembersAnswersToStringInAnotherWay()
    {
        var kind = CliTypeIdentity.GenericInstantiation(Type("Outer`1+Kind"), [Type("Shape")]);

        var changed = Read(new(ImmutableHashSet.Create("Next"), [Type("Shape")]), [Type("Mood"), Type("Still"), CliTypeIdentity.SzArray(Type("Mood")), Type("Shape"), kind], Key("Mood"), Key("Outer`1+Kind"));

        Assert.Equal(["Next", "ToString"], changed.Names.Order(StringComparer.Ordinal));
        Assert.Equal([Type("Shape"), Type("Mood"), kind], changed.Receivers);
    }

    // No virtual call reaches one that nothing boxed.
    [Fact]
    public void WithoutABoxOfOneTheOverridesAreAsTheyWere()
    {
        var overrides = new ChangedOverrides(ImmutableHashSet.Create("Next"), [Type("Shape")]);

        Assert.Same(overrides, Read(overrides, [Type("Mood"), Type("Still")]));
        Assert.Same(overrides, Read(overrides, [Type("Still")], Key("Mood")));
    }

    [Fact]
    public void WhatStandsInTheWayOfTheOverridesStays()
    {
        Assert.False(new ChangedEnumTextReader(new Overrides(CutoffFinding<ChangedOverrides>.Blocked("in the way")), StageFixtures.Silent<IChangedEnumReader>())
            .Read(RoundFixtures.Program, RoundFixtures.Request(), RoundFixtures.Kept(), _program.Services).Holds(out _, out var obstacle));
        Assert.Equal("in the way", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (overrides, enums) = (new Overrides(ChangedOverrides.None), StageFixtures.Silent<IChangedEnumReader>());
        var reader = new ChangedEnumTextReader(overrides, enums);

        Assert.Throws<ArgumentNullException>("overrides", () => new ChangedEnumTextReader(null!, enums));
        Assert.Throws<ArgumentNullException>("enums", () => new ChangedEnumTextReader(overrides, null!));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(null!, RoundFixtures.Request(), RoundFixtures.Kept(), _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => reader.Read(RoundFixtures.Program, null!, RoundFixtures.Kept(), _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(RoundFixtures.Program, RoundFixtures.Request(), RoundFixtures.Kept(), null!));
    }

    private ChangedOverrides Read(ChangedOverrides overrides, CliTypeIdentity[] allocated, params EntityKey[] enums)
    {
        Assert.True(new ChangedEnumTextReader(new Overrides(overrides), new Enums(enums)).Read(new EditedProgram(allocated, new Dictionary<EntityKey, string>()),
            RoundFixtures.Request(), RoundFixtures.Kept(), _program.Services).Holds(out var changed, out var obstacle), obstacle);
        return changed!;
    }

    private CliTypeIdentity Type(string name) => CliTypeIdentity.FromDefinition(_program.Services.Types.GetTypeDefinition(Key(name)));

    private EntityKey Key(string name) => _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name).Key;

    private sealed class Overrides(CutoffFinding<ChangedOverrides> found) : IChangedOverrideReader
    {
        public CutoffFinding<ChangedOverrides> Read(EditedProgram program, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata) => found;
    }

    private sealed class Enums(EntityKey[] changed) : IChangedEnumReader
    {
        public IReadOnlySet<EntityKey> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata) => changed.ToHashSet();
    }
}
