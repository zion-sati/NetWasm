// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class KeptCompilationReaderTests
{
    private static readonly byte[] Facts = new KeptCompilationFacts("these options", 96, StageFixtures.Manifest, [], [], 0x06000001, false, null, null).In(new([], [], [], [])).Facts;

    // Each thing the cutoff needs of the last compile, missing or different in turn, says so.
    [Theory]
    [InlineData(false, true, "these options", "no compile was kept")]
    [InlineData(true, false, "these options", "the last compile kept no facts")]
    [InlineData(true, true, "others", "the last compile ran with other options")]
    [InlineData(true, true, "these options", "the last compile's plans cannot be replayed")]
    [InlineData(true, true, "these options", "the last compile kept no function indices", 0x06000001, false)]
    [InlineData(true, true, "these options", "the program has another entry point", 0x06000002)]
    [InlineData(true, true, "these options", "the program has another entry point", 0)]
    public void SaysWhatTheLastCompileLacks(bool wasKept, bool hasFacts, string options, string obstacle, int entry = 0x06000001,
        bool hasIndices = true)
    {
        var reader = new KeptCompilationReader(new Loader(wasKept ? new([1], hasIndices ? UnitFunctionIndices.Write(new Dictionary<string, int> { ["M"] = 3 }, 0) : [], [], hasFacts ? Facts : []) : null), new Fingerprinter(options),
            new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner());

        Assert.False(reader.Read(new(EmissionFixtures.Options, null!, Prepared(entry), StageFixtures.Inputs), ValidationTestData.Methods(),
            ValidationTestData.Fields()).Holds(out _, out var found));

        Assert.Equal(obstacle, found);
    }

    // Another build may have kept its files since the inputs were read.
    [Fact]
    public void ACompileOfOtherInputsIsNotRead()
    {
        var reader = new KeptCompilationReader(new Loader(new([1], [], [], Facts) { Compile = Guid.NewGuid() }), new Fingerprinter("these options"), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner());

        Assert.False(reader.Read(new(EmissionFixtures.Options, null!, Prepared(0x06000001), StageFixtures.Inputs), ValidationTestData.Methods(),
            ValidationTestData.Fields()).Holds(out _, out var found));

        Assert.Equal("the inputs are not those of the compile that was kept", found);
    }

    // The plans may have been read for an edit before the one that removes a definition.
    [Theory]
    [InlineData(0x06000009, true)]
    [InlineData(0x06000008, false)]
    [InlineData(null, false)]
    public void PlansThatNameARemovedDefinitionAreNotUsed(int? removed, bool isNamed)
    {
        var plans = new UnitPlans(null!, null!, null!) { NamedDefinitions = new HashSet<EntityKey> { new(new("App"), 0x06000009) } };
        var request = new EarlyCutoffRequest(EmissionFixtures.Options, EmissionFixtures.Snapshot, Prepared(0x06000001), StageFixtures.Inputs with
        {
            Changes = new([new("App", AssemblyInputChange.BodiesChanged, []) { Removed = removed is { } token ? [new(token, "Old", 0x02000001, "Plain")] : [] }], 0),
        });
        var reader = Reader(new([1], UnitFunctionIndices.Write(new Dictionary<string, int> { ["M"] = 3 }, 0), [], Facts), new Plans(plans, removed is not null));

        if (isNamed)
        {
            Assert.Equal("Plain.Old was removed, and the app still has it",
                Assert.Throws<RemovedDefinitionException>(() => reader.Read(request, ValidationTestData.Methods(), ValidationTestData.Fields())).Message);
            return;
        }

        Assert.True(reader.Read(request, ValidationTestData.Methods(), ValidationTestData.Fields()).Holds(out var kept, out _));
        Assert.Same(plans, kept.Plans);
        // The answers are read when the first is asked for.
        Assert.Throws<InvalidOperationException>(() => kept.Units.Answers);
    }

    // The program still has the members of a type that is gone, and answers for them.
    [Fact]
    public void PlansMayNameAMemberOfATypeTheProgramStillHas()
    {
        using var program = new LoadedFields("public class Circle { public int Old() => 1; }");
        var old = program.Metadata.Methods.Single(static method => method.Name == "Old");
        var plans = new UnitPlans(null!, null!, null!) { NamedDefinitions = new HashSet<EntityKey> { old.Key } };
        var request = new EarlyCutoffRequest(EmissionFixtures.Options, program.Without("Circle"), Prepared(0x06000001), StageFixtures.Inputs with
        {
            Changes = new([new("App", AssemblyInputChange.BodiesChanged, []) { Removed = [new(old.Key.MetadataToken, "Old", old.DeclaringType.MetadataToken, "Circle")] }], 0),
        });
        // The definitions are the program's own.
        var reader = Reader(new([1], UnitFunctionIndices.Write(new Dictionary<string, int> { ["M"] = 3 }, 0), [], Facts), new Plans(plans, false));

        Assert.True(reader.Read(request, ValidationTestData.Methods(), ValidationTestData.Fields()).Holds(out var kept, out var obstacle), obstacle);
        Assert.Same(plans, kept.Plans);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var reader = new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner());
        var request = new EarlyCutoffRequest(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs);

        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, ValidationTestData.Methods(), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(request, null!, ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(request, ValidationTestData.Methods(), null!));
        Assert.Throws<ArgumentNullException>("keptCompiles", () => new KeptCompilationReader(null!, new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("optionFingerprints", () => new KeptCompilationReader(new Loader(null), null!, new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("functionIndices", () => new KeptCompilationReader(new Loader(null), new Fingerprinter(""), null!, new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("plans", () => new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), null!, new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("units", () => new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), null!, new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("remaining", () => new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), null!, new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("types", () => new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), null!, new AppendedInitializerJoiner()));
        Assert.Throws<ArgumentNullException>("initializers", () => new KeptCompilationReader(new Loader(null), new Fingerprinter(""), new KeptFunctionIndexReader(), new KeptPlanReader(new RecordingDefinitionsFactory()), new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new KeptPlanReader(null!));
        Assert.Throws<ArgumentNullException>("kept", () => new KeptPlanReader(new RecordingDefinitionsFactory()).Read(null!, StageFixtures.Inputs, ValidationTestData.Methods(), ValidationTestData.Fields()));
    }

    private static KeptCompilationReader Reader(UnitKeptCompile kept, IKeptPlanReader plans) =>
        new(new Loader(kept), new Fingerprinter("these options"), new KeptFunctionIndexReader(), plans, new Stores(), new RemainingDefinitionsFactory(), new AppendedTypeJoiner(new NullableTypeResolver()), new AppendedInitializerJoiner());

    // A program whose entry point has the token, or none at 0.
    private static CompilationPreparation Prepared(int entry)
    {
        var assembly = new AssemblyIdentity("App");
        return new(ComponentBoundaryContract.Empty, new(entry == 0 ? null : new MethodDefinitionModel(new(assembly, entry),
            new(assembly, 0x02000001), "Main", true, MethodSignatureModel.Create(CliValueKind.Void), 0), []), [], ReachabilityRoots.Empty, null, null,
            StageFixtures.Prepared.OptimizationSettings, PlatformWorldCapabilities.Of(false, false, false));
    }

    // What was kept is refused before anything of the unit store is read.
    private sealed class Stores : IKeptUnitStoreOpener
    {
        public UnitStore Open(string directory, Guid compile) => throw new InvalidOperationException("The unit store was read.");
    }

    // Reads them with the edited program's own definitions, or with those that know what the edit removed.
    private sealed class Plans(UnitPlans plans, bool isGuarded) : IKeptPlanReader
    {
        public UnitPlans Read(UnitKeptCompile kept, CompilationInputObservation inputs, IMethodRepository methods, IFieldRepository fields)
        {
            Assert.Equal((isGuarded, isGuarded), (methods is RemainingMethodRepository, fields is RemainingFieldRepository));
            return plans;
        }
    }

    private sealed class Loader(UnitKeptCompile? kept) : IUnitKeptCompileLoader
    {
        public UnitKeptCompile? Load(string location)
        {
            Assert.Equal(StageFixtures.Inputs.Directory, location);
            return kept;
        }
    }

    private sealed class Fingerprinter(string fingerprint) : ICompilationOptionsFingerprinter
    {
        public string Fingerprint(CompilerOptions options)
        {
            Assert.Same(EmissionFixtures.Options, options);
            return fingerprint;
        }
    }
}
