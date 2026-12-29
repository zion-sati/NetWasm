// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningProgramReaderTests
{
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(EmissionFixtures.App, "", "Shape", isValueType: false);
    private static readonly CliTypeIdentity Name = CliTypeIdentity.Named(EmissionFixtures.App, "", "Name", isValueType: false);
    private static readonly ProgramNumbers Numbers = new() { NextFunction = 40 };
    private static readonly HostInteropModuleImport Module = new("app.first", "./first.js", "EntryPoint::Load");
    private static readonly MethodInstanceModel Call = EditedMethodFixtures.Method(0x06000002);

    // What delegates of the last full compile may call, and of an edit after it.
    private static readonly UnitMethodInstance Listed = new(new(EditedMethodFixtures.App, 0x06000002), [1]), Added = new(new(EditedMethodFixtures.App, 0x06000003), [2]);

    // The static constructors that edits gave: one of an earlier edit, and one of this.
    private static readonly ImmutableArray<GivenStaticConstructor> Given = [new(new(EditedMethodFixtures.App, 0x06000004), []), new(new(EditedMethodFixtures.App, 0x06000005), [])];

    [Theory]
    [InlineData(AssemblyInputChange.Unchanged)]
    [InlineData(AssemblyInputChange.BodiesChanged)]
    [InlineData(AssemblyInputChange.Extended)]
    [InlineData(AssemblyInputChange.Reannotated)]
    [InlineData(AssemblyInputChange.Joined)]
    public void TheLastCompilesProgramIsTheOneThatRuns(AssemblyInputChange change)
    {
        Assert.True(Read(Request(change), Kept()).Holds(out var running, out _));

        Assert.Equal([7, 7], running.Module);
        Assert.Equal(HotReloadBuild.Identify([7, 7]), running.Id);
        Assert.Same(Numbers, running.Numbers);
        Assert.Equal([3, 4], running.SlottedFunctions);
        Assert.Equal(["feature"], running.RuntimeFeatures);
        Assert.Equal([Module], running.ModuleImports);
        Assert.Equal([Shape], running.AllocatedTypes);
        Assert.Equal([Name], running.RuntimeTypes);
        Assert.Equal([Call], running.CallableMethods);
        Assert.Equal(Given, running.StaticConstructors);
        Assert.Equal([5, 9], running.NamedTypes.Order());
    }

    [Fact]
    public void AnotherSetOfAssembliesStartsAgain()
    {
        Assert.Equal("App changed a type or member it had, an attribute, a reference, a resource or its first module initializer", Blocked(Request(AssemblyInputChange.ShapeChanged), Kept()));
        Assert.Equal("App was replaced", Blocked(Request(AssemblyInputChange.Unknown), Kept()));
        Assert.Equal("the app no longer has an assembly it had", Blocked(Request(AssemblyInputChange.Unchanged, removed: 1), Kept()));
    }

    [Fact]
    public void WithoutAnEarlierCompileNothingRuns() =>
        Assert.Equal("no earlier compile", Blocked(new(EmissionFixtures.Options, EmissionFixtures.Snapshot, StageFixtures.Prepared, StageFixtures.Inputs), Kept()));

    [Fact]
    public void AKeptCompileMustBeReadable() =>
        Assert.Equal("unread", Blocked(Request(AssemblyInputChange.BodiesChanged), CutoffFinding<KeptCompilation>.Blocked("unread")));

    [Fact]
    public void AProgramWithoutRoomTakesNoEdit()
    {
        var kept = SymbolNumberingFixtures.Kept(null);
        Assert.Equal("the last compile left no room for edits", Blocked(Request(AssemblyInputChange.BodiesChanged), kept));
    }

    // Of an object, or of a Type object alone.
    [Fact]
    public void ATypeThatIsGoneStartsAgain()
    {
        var request = Request(AssemblyInputChange.BodiesChanged);
        Assert.Equal("Shape is gone", Blocked(request, Kept(), gone: Shape));
        Assert.Equal("Name is gone", Blocked(request, Kept(), gone: Name));
    }

    [Fact]
    public void AnInitialValueThatDoesMoreStartsAgain() =>
        Assert.Equal("runs code", Blocked(Request(AssemblyInputChange.BodiesChanged), Kept(), initialized: "runs code"));

    [Fact]
    public void AStaticFieldInPlaceOfAnotherStartsAgain() =>
        Assert.Equal("replaced", Blocked(Request(AssemblyInputChange.BodiesChanged), Kept(), replaced: "replaced"));

    [Fact]
    public void AMethodOfADelegateThatIsGoneStartsAgain() =>
        Assert.Equal("a call is gone", Blocked(Request(AssemblyInputChange.BodiesChanged), Kept(), uncallable: "a call is gone"));

    [Fact]
    public void NeedsItsCollaboratorsAndRequest()
    {
        var metadata = Fake<IProgramMetadataServicesFactory>(null);
        var fields = Fake<IReplacedFieldObstacleFinder>(null);
        var kept = Fake<IKeptCompilationReader>(null);
        var constructors = Fake<IStaticConstructorObstacleFinder>(null);
        var given = Fake<IGivenStaticConstructorReader>(null);
        var identities = Fake<ITypeIdentityResolverFactory>(null);
        var types = Fake<IRunningTypeReader>(null);
        var numbers = Fake<IRunningNumbersReader>(null);
        var callables = Fake<IRunningCallableReader>(null);
        var guards = Fake<IStaticInitializerGuardRemover>(null);
        var names = new TypeSymbolIdReader();
        Assert.Throws<ArgumentNullException>("metadataServices", () => new RunningProgramReader(null!, fields, kept, given, constructors, identities, types, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("replacedFields", () => new RunningProgramReader(metadata, null!, kept, given, constructors, identities, types, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("keptCompilations", () => new RunningProgramReader(metadata, fields, null!, given, constructors, identities, types, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("givenConstructors", () => new RunningProgramReader(metadata, fields, kept, null!, constructors, identities, types, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("staticConstructors", () => new RunningProgramReader(metadata, fields, kept, given, null!, identities, types, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("identities", () => new RunningProgramReader(metadata, fields, kept, given, constructors, null!, types, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("types", () => new RunningProgramReader(metadata, fields, kept, given, constructors, identities, null!, callables, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("callables", () => new RunningProgramReader(metadata, fields, kept, given, constructors, identities, types, null!, numbers, guards, names));
        Assert.Throws<ArgumentNullException>("numbers", () => new RunningProgramReader(metadata, fields, kept, given, constructors, identities, types, callables, null!, guards, names));
        Assert.Throws<ArgumentNullException>("guards", () => new RunningProgramReader(metadata, fields, kept, given, constructors, identities, types, callables, numbers, null!, names));
        Assert.Throws<ArgumentNullException>("typeNames", () => new RunningProgramReader(metadata, fields, kept, given, constructors, identities, types, callables, numbers, guards, null!));
        Assert.Throws<ArgumentNullException>("request", () => new RunningProgramReader(metadata, fields, kept, given, constructors, identities, types, callables, numbers, guards, names).Read(null!));
    }

    private static T Fake<T>(object? result) where T : class => EmissionFixtures.Fake<T>((_, _) => result);

    private static byte[] TypeNames(params int[] types) => new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, new('0', 32),
        [.. types.Select(static type => new SymbolSidecarEntry(type, ["Name", null, "Name", "Name"]))]).Bytes;

    private static KeptCompilation Kept()
    {
        var kept = SymbolNumberingFixtures.Kept(null, new(500, 900, 12, 40, 90) { DelegateTargets = [Added], StaticConstructors = Given[..1] });
        return kept with
        {
            Compile = new([7, 7], [], [], []),
            Facts = kept.Facts with { InteropManifest = kept.Facts.InteropManifest with { ModuleImports = [Module] }, SlottedFunctions = [3, 4], RuntimeFeatures = ["feature"], TypeSymbols = TypeNames(5, 9) },
            Plans = new(null!, null!, new UnitProgramFacts([Shape], new Dictionary<EntityKey, string>(), new HashSet<string>(),
                new Dictionary<string, ManagedByRefMethodEffects>(), new Dictionary<string, ImmutableArray<string>>())
            { RuntimeTypes = [Name], CallableMethods = [Listed] }),
        };
    }

    private static EarlyCutoffRequest Request(AssemblyInputChange change, int removed = 0)
    {
        var last = new CompilationInputs([new("App", default, null)]);
        return new(EmissionFixtures.Options, EmissionFixtures.Snapshot, StageFixtures.Prepared,
            StageFixtures.Inputs with { Previous = last, Changes = new([new("App", change, [])], removed) });
    }

    private static string? Blocked(EarlyCutoffRequest request, CutoffFinding<KeptCompilation> kept, CliTypeIdentity? gone = null, string? uncallable = null, string? initialized = null, string? replaced = null)
    {
        Assert.False(Read(request, kept, gone, uncallable, initialized, replaced).Holds(out _, out var obstacle));
        return obstacle;
    }

    private static CutoffFinding<RunningProgram> Read(EarlyCutoffRequest request, CutoffFinding<KeptCompilation> kept, CliTypeIdentity? gone = null,
        string? uncallable = null, string? initialized = null, string? replaced = null) =>
        new RunningProgramReader(Fake<IProgramMetadataServicesFactory>(EmissionFixtures.Services()), Fake<IReplacedFieldObstacleFinder>(replaced), Fake<IKeptCompilationReader>(kept),
            EmissionFixtures.Fake<IGivenStaticConstructorReader>((_, arguments) =>
            {
                Assert.Equal(Given[..1], (ImmutableArray<GivenStaticConstructor>)arguments[1]!);
                return Given;
            }),
            EmissionFixtures.Fake<IStaticConstructorObstacleFinder>((_, arguments) =>
            {
                Assert.Equal(Given, (ImmutableArray<GivenStaticConstructor>)arguments[1]!);
                return initialized;
            }),
            Fake<ITypeIdentityResolverFactory>(Fake<ITypeIdentityResolver>(null)),
            EmissionFixtures.Fake<IRunningTypeReader>((_, arguments) => ((UnitProgramFacts)arguments[0]!).AllocatedTypes is var types && gone is not null && types.Contains(gone)
                ? CutoffFinding<IReadOnlyCollection<CliTypeIdentity>>.Blocked($"{gone.FullName} is gone")
                : new List<CliTypeIdentity>(types)),
            EmissionFixtures.Fake<IRunningCallableReader>((_, arguments) =>
            {
                Assert.Equal([Listed, Added], ((UnitProgramFacts)arguments[0]!).CallableMethods);
                return uncallable is null ? (CutoffFinding<MethodInstanceModel[]>)new[] { Call } : CutoffFinding<MethodInstanceModel[]>.Blocked(uncallable);
            }),
            Fake<IRunningNumbersReader>(Numbers with { NextFunction = 39 }),
            EmissionFixtures.Fake<IStaticInitializerGuardRemover>((_, arguments) =>
            {
                Assert.Equal(39, ((ProgramNumbers)arguments[0]!).NextFunction);
                Assert.Same(request.Inputs, arguments[1]);
                return Numbers;
            }), new TypeSymbolIdReader()).Read(request);
}
