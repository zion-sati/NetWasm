// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class NeededMethodRoundRunnerTests
{
    private static readonly WrittenMethod First = new(Method(0x06000001).Definition.Key), Second = new(Method(0x06000002).Definition.Key), Third = new(Method(0x06000003).Definition.Key);

    // What a round needs is the next one, once.
    [Fact]
    public void TheMethodsThatARoundNeedsAreTheNextOne()
    {
        var runner = new NeededMethodRoundRunner(new Missing(new() { [First] = [Second, First], [Second] = [Third] }), new Initializers(Third));

        Assert.True(runner.Run([First], RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request(), RoundFixtures.Kept(), EditedMethodFixtures.Metadata()).Holds(out var ran, out _));

        Assert.Equal([[First.Definition], [Second.Definition, Third.Definition]], RoundFixtures.Names(ran!));
        Assert.Equal([Second, Third], ran!.Added);
        Assert.Empty(ran.Declarations);
    }

    [Fact]
    public void NoMethodNeedsNoRound()
    {
        Assert.True(new NeededMethodRoundRunner(new Missing([]), new Initializers()).Run([], RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request(), RoundFixtures.Kept(), EditedMethodFixtures.Metadata())
            .Holds(out var ran, out _));

        Assert.Empty(ran!.Rounds);
        Assert.Empty(ran.Added);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var runner = new NeededMethodRoundRunner(new Missing([]), new Initializers());
        var (program, analysis, request, kept) = (RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request(), RoundFixtures.Kept());

        Assert.Throws<ArgumentNullException>("missing", () => new NeededMethodRoundRunner(null!, new Initializers()));
        Assert.Throws<ArgumentNullException>("initializers", () => new NeededMethodRoundRunner(new Missing([]), null!));
        Assert.Throws<ArgumentNullException>("program", () => runner.Run([], null!, analysis, request, kept, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("analysis", () => runner.Run([], program, null!, request, kept, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("request", () => runner.Run([], program, analysis, null!, kept, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => runner.Run([], program, analysis, request, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => runner.Run([], program, analysis, request, kept, null!));
    }

    private sealed class Missing(Dictionary<WrittenMethod, WrittenMethod[]> needs) : IMissingMethodFinder
    {
        public ImmutableArray<WrittenMethod> Find(EditedMethods callers, UnitProgramFacts program, IReadOnlySet<InputFingerprint> items, ProgramMetadataServices metadata) =>
            [.. callers.Methods.SelectMany(caller => needs.GetValueOrDefault(new(caller.Method.Definition.Key), []))];
    }

    private sealed class Initializers(params WrittenMethod[] constructors) : IMissingInitializerFinder
    {
        public ImmutableArray<WrittenMethod> Find(EditedMethods methods, KeptCompilation kept, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata) => [.. constructors];
    }
}
