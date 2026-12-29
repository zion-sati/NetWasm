// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class MissingInitializerFinderTests
{
    private const string Source = "public class Has { static object s_one = new(); } public class Plain { } public class Generic<T> { static object s_one = new(); }";

    [Fact]
    public void ATypeTheProgramLacksBringsItsStaticConstructor()
    {
        using var program = new LoadedFields(Source);
        EntityKey[] types = [.. program.Metadata.Types.Where(static type => type.Key.Assembly.Name == "App" && type.Name != "<Module>").Select(static type => type.Key)];
        var finder = new MissingInitializerFinder(StageFixtures.Recording<IAddedTypeReader>([], types.ToImmutableArray()));

        Assert.Equal([new WrittenMethod(program.StaticConstructor("Has").Key)], finder.Find(Edited(), Kept(new(100, 200, 1, 10, 20)), program.Metadata, program.Services));
        Assert.Empty(finder.Find(Edited(), Kept(null), program.Metadata, program.Services));
    }

    // A static field may be all the code names of its class. The last full compile, or an earlier edit, may have brought the constructor.
    [Fact]
    public void AStaticFieldBringsItsClassesStaticConstructorOnce()
    {
        using var program = new LoadedFields("public static class Has { public static object One = new(); public static object Other; } public class Plain { public static int None; }");
        var constructor = program.StaticConstructor("Has");
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        var methods = Edited() with
        {
            Methods = [analysis with { Instructions = analysis.Instructions with { Entities = [new(CilOperation.LoadStaticField, program.Field("One").Key),
                new(CilOperation.StoreStaticField, program.Field("Other").Key), new(CilOperation.LoadStaticFieldAddress, program.Field("None").Key)] } }],
        };
        var finder = new MissingInitializerFinder(EmissionFixtures.Fake<IAddedTypeReader>(static (_, _) => ImmutableArray<EntityKey>.Empty));
        var kept = Kept(new(100, 200, 1, 10, 20));

        Assert.Equal([new WrittenMethod(constructor.Key)], finder.Find(methods, kept, program.Metadata, program.Services));
        Assert.Empty(finder.Find(methods, Kept(new(100, 200, 1, 10, 20) { Initializers = [new(new(constructor.Key), 11, 12, 104)] }), program.Metadata, program.Services));
        Assert.Empty(finder.Find(methods, kept with { Plans = Plans(kept.Plans.Program with { DirectMethods = new Dictionary<EntityKey, string> { [constructor.Key] = "has" } }) }, program.Metadata, program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var (finder, kept) = (new MissingInitializerFinder(StageFixtures.Silent<IAddedTypeReader>()), Kept(null));

        Assert.Throws<ArgumentNullException>("types", () => new MissingInitializerFinder(null!));
        Assert.Throws<ArgumentNullException>("methods", () => finder.Find(null!, kept, program.Metadata, program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(Edited(), null!, program.Metadata, program.Services));
        Assert.Throws<ArgumentNullException>("snapshot", () => finder.Find(Edited(), kept, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), kept, program.Metadata, null!));
    }

    private static KeptCompilation Kept(PatchLedger? ledger) => new(new([1], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = ledger },
        Plans(Program()), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);
}
