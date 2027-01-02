// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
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
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        // An array has no static constructor.
        CliTypeIdentity[] types = [.. program.Metadata.Types.Where(static type => type.Key.Assembly.Name == "App" && type.Name != "<Module>").Select(type => identities.GetTypeIdentity(type.Key)), CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I4))];
        var finder = new MissingInitializerFinder(StageFixtures.Recording<IAddedTypeReader>([], types.ToImmutableArray()), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()));

        Assert.Equal([new WrittenMethod(program.StaticConstructor("Has").Key)], finder.Find(Edited(), Kept(new(100, 200, 1, 10, 20)), Request(program), program.Services));
        Assert.Empty(finder.Find(Edited(), Kept(null), Request(program), program.Services));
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
        var finder = new MissingInitializerFinder(EmissionFixtures.Fake<IAddedTypeReader>(static (_, _) => ImmutableArray<CliTypeIdentity>.Empty), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()));
        var kept = Kept(new(100, 200, 1, 10, 20));

        Assert.Equal([new WrittenMethod(constructor.Key)], finder.Find(methods, kept, Request(program), program.Services));
        Assert.Empty(finder.Find(methods, Kept(new(100, 200, 1, 10, 20) { Initializers = [new(new(constructor.Key), 11, 12, 104)] }), Request(program), program.Services));
        Assert.Empty(finder.Find(methods, kept with { Plans = Plans(kept.Plans.Program with { DirectMethods = new Dictionary<EntityKey, string> { [constructor.Key] = "has" } }) }, Request(program), program.Services));
    }

    // The program may have named the class and used nothing of it.
    [Fact]
    public void TheFirstObjectOfATypeTheProgramHasBringsItsStaticConstructor()
    {
        using var program = new LoadedFields(Source);
        var has = CliTypeIdentity.FromDefinition(program.Metadata.Types.Single(static type => type.Name == "Has"));
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        var methods = Edited() with { Methods = [analysis with { Instructions = analysis.Instructions with { AllocatedTypes = [has] } }] };
        var finder = new MissingInitializerFinder(EmissionFixtures.Fake<IAddedTypeReader>(static (_, _) => ImmutableArray<CliTypeIdentity>.Empty), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()));
        var kept = Kept(new(100, 200, 1, 10, 20));
        kept = kept with { Plans = kept.Plans with { Numbers = ProgramNumbers.None with { Types = ImmutableDictionary<string, TypeNumber>.Empty.Add(has.CanonicalName, new(1, 1)) } } };

        Assert.Equal([new WrittenMethod(program.StaticConstructor("Has").Key)], finder.Find(methods, kept, Request(program), program.Services));
        Assert.Empty(finder.Find(methods, kept with { Plans = kept.Plans with { Program = kept.Plans.Program with { AllocatedTypes = [has] } } }, Request(program), program.Services));
    }

    // Each instantiation runs one of its own, and an open one none.
    [Fact]
    public void AnInstantiationBringsAStaticConstructorOfItsOwn()
    {
        using var program = new LoadedFields("public class Each<T> { public static T One; public T Own; static Each() { One = default; } } public class Plain<T> { public static T None; }");
        var number = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        CliTypeIdentity Of(string name, CliTypeIdentity argument) => CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(program.Metadata.Types.Single(type => type.Name == name)), [argument]);
        var (each, other) = (Of("Each`1", number), Of("Each`1", CliTypeIdentity.FromStackKind(CliValueKind.I8)));
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        var methods = Edited() with
        {
            Methods = [analysis with { Instructions = analysis.Instructions with { Fields = [new(program.Field("One"), each, number), new(program.Field("Own"), other, number), new(program.Field("None"), Of("Plain`1", number), number)] } }],
        };
        var kept = Kept(new(100, 200, 1, 10, 20));
        var silent = new MissingInitializerFinder(EmissionFixtures.Fake<IAddedTypeReader>(static (_, _) => ImmutableArray<CliTypeIdentity>.Empty), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()));

        var constructor = Assert.Single(silent.Find(methods, kept, Request(program), program.Services));

        Assert.Equal((program.StaticConstructor("Each`1").Key, each), (constructor.Definition, constructor.Constructed!.DeclaringType));
        Assert.Equal(CompiledMethodKey.Of(constructor.Constructed), constructor.Key);
        // An added type of the program's needs one too, and an edit before may have brought it.
        var added = new MissingInitializerFinder(EmissionFixtures.Fake<IAddedTypeReader>((_, _) => ImmutableArray.Create(each, other, CliTypeIdentity.FromDefinition(program.Metadata.Types.Single(static type => type.Name == "Each`1")))), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()));
        Assert.Equal([each, other], added.Find(methods, kept, Request(program), program.Services).Select(static found => found.Constructed!.DeclaringType));
        Assert.Equal([other], added.Find(methods, Kept(new(100, 200, 1, 10, 20) { Initializers = [new(constructor.Key, 11, 12, 104)] }), Request(program), program.Services).Select(static found => found.Constructed!.DeclaringType));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var (finder, kept) = (new MissingInitializerFinder(StageFixtures.Silent<IAddedTypeReader>(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher())), Kept(null));

        Assert.Throws<ArgumentNullException>("types", () => new MissingInitializerFinder(null!, new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher())));
        Assert.Throws<ArgumentNullException>("made", () => new MissingInitializerFinder(StageFixtures.Silent<IAddedTypeReader>(), null!));
        Assert.Throws<ArgumentNullException>("methods", () => finder.Find(null!, kept, Request(program), program.Services));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(Edited(), null!, Request(program), program.Services));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(Edited(), kept, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(Edited(), kept, Request(program), null!));
    }

    private static EarlyCutoffRequest Request(LoadedFields program) => RoundFixtures.Request() with { Metadata = program.Metadata };

    private static KeptCompilation Kept(PatchLedger? ledger) => new(new([1], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = ledger },
        Plans(Program()), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);
}
