// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class HeldCompileTests
{
    private static readonly Guid Compile = Guid.NewGuid();
    private static readonly HeldPlans Plans = new(Compile, new(null!, null!, null!) { Numbers = new() });
    private static readonly UnitPlans Decoded = new(null!, null!, null!);
    private static readonly HeldCompile Held = new(new("units", CompilationInputs.Empty) { Compile = Compile }, new([1], [], [], []) { Compile = Compile },
        UnitFunctionIndices.Read([]))
    { Plans = Plans };

    [Fact]
    public void ACompileFindsWhatIsHeld()
    {
        Assert.Same(Held.Inputs, new HeldLastCompilationInputReader(Held).Read(EmissionFixtures.Options));
        Assert.Same(Held.Kept, new HeldUnitKeptCompileLoader(Held).Load("units"));
        Assert.Same(Held.Functions, new HeldFunctionIndexReader(Held).Read(Held.Kept));
    }

    // Plans name methods by the definitions of the compile they are of, which an edit of bodies leaves as they are.
    [Theory]
    [InlineData(AssemblyInputChange.Unchanged, true, true)]
    [InlineData(AssemblyInputChange.BodiesChanged, true, true)]
    [InlineData(AssemblyInputChange.BodiesChanged, false, false)]
    [InlineData(AssemblyInputChange.Extended, true, false)]
    [InlineData(AssemblyInputChange.ShapeChanged, true, false)]
    public void HeldPlansServeAnEditOfBodies(AssemblyInputChange change, bool hasPlans, bool isServed)
    {
        var inputs = StageFixtures.Inputs with { Changes = new([new("App", change, [])], 0) };
        var files = new Files();
        var decoder = new Decoder();
        var served = new ServedPlans { Plans = Plans.Plans };
        var keys = served.Keys;

        var plans = new HeldPlanReader(Held with { Plans = hasPlans ? Plans : null }, served, files, decoder).Read(Held.Kept, inputs, ValidationTestData.Methods(), ValidationTestData.Fields());

        Assert.Same(isServed ? Plans.Plans : Decoded, plans);
        Assert.Same(plans, served.Plans);
        // The keys of types go with the definitions they were resolved over.
        Assert.Same(isServed ? Plans.Keys : keys, served.Keys);
        Assert.Same(served.Keys, new HeldTypeRelationshipKeyCacheProvider(served).Get());
        // The rest is decoded over the new definitions, but the numbers name none.
        Assert.Same(isServed || !hasPlans ? null : Plans.Plans.Numbers, decoder.Numbers);
        Assert.Equal(isServed ? [] : [(inputs.Directory, Compile)], files.Loads);
        // The bytes come from the disk, as the held compile has none.
        Assert.Equal(isServed ? [] : [7], decoder.Bytes);
    }

    // One request takes it, whatever becomes of that, and only while the disk has the same compile.
    [Fact]
    public void IsTakenOnce()
    {
        var slot = new HeldCompileSlot { Compile = Held };
        var ids = new Ids { Kept = Compile };
        var taker = new HeldCompileTaker(slot, ids);

        Assert.Same(Held, taker.Take());
        Assert.Null(slot.Compile);
        Assert.Null(taker.Take());

        slot.Compile = Held;
        ids.Kept = Guid.NewGuid();
        Assert.Null(taker.Take());
        Assert.Null(slot.Compile);

        slot.Compile = Held;
        ids.Kept = null;
        Assert.Null(taker.Take());
    }

    // The files that are kept wait, in the order the compile leaves them.
    [Fact]
    public void KeptFilesWaitForTheAnswer()
    {
        var work = new WorkAfterAnswer();
        List<object?[]> recorded = [], written = [];
        var recorder = new DeferredCompilationInputRecorder(StageFixtures.Recording<ICompilationInputRecorder>(recorded), work);
        Func<UnitKeptCompile> compile = static () => Held.Kept;

        var suspensions = FrozenDictionary<string, ImmutableArray<SuspensionPoint>>.Empty;
        recorder.Record(StageFixtures.Inputs, suspensions);
        new DeferredKeptCompileWriter(StageFixtures.Recording<IKeptCompileWriter>(written), work).Write("units", compile);
        recorder.Record(StageFixtures.Inputs, StageFixtures.Program);
        Assert.Empty(recorded);
        Assert.Empty(written);

        work.Steps.Dequeue()();
        Assert.Equal([[StageFixtures.Inputs, suspensions]], recorded);
        Assert.Empty(written);
        work.Steps.Dequeue()();
        Assert.Equal([["units", compile]], written);
        work.Steps.Dequeue()();
        Assert.Equal([[StageFixtures.Inputs, suspensions], [StageFixtures.Inputs, StageFixtures.Program]], recorded);
        Assert.Empty(work.Steps);
    }

    // Whose bytes are on the disk alone.
    [Fact]
    public void ThePlansOfTheServedCompileAreHeldOnceItIsKept()
    {
        List<object?[]> committed = [];
        var plans = new HeldPlans(Compile, Plans.Plans);
        var served = new ServedPlans();
        var slot = new HeldCompileSlot();
        var committer = new HeldUnitKeptCompileCommitter(StageFixtures.Recording<IUnitKeptCompileCommitter>(committed), Held with { Plans = plans }, served, slot);
        var next = Held.Kept with { Compile = Guid.NewGuid() };

        committer.Commit("units", next);

        Assert.Equal(["units", next], Assert.Single(committed));
        // The compile read none.
        Assert.Equal(Compile, plans.Compile);

        served.Plans = Decoded;
        var gone = new HeldUnitKeptCompileCommitter(EmissionFixtures.Fake<IUnitKeptCompileCommitter>(static (_, _) => throw new IOException("gone")), Held with { Plans = plans }, served, slot);
        Assert.Throws<IOException>(() => gone.Commit("units", next));
        Assert.Equal(Compile, plans.Compile);
        Assert.Same(Plans.Plans, plans.Plans);
        Assert.NotSame(served.Keys, plans.Keys);

        // From now on they are this compile's, over its definitions.
        committer.Commit("units", next);
        Assert.Equal(next.Compile, plans.Compile);
        Assert.Same(Decoded, plans.Plans);
        Assert.Same(served.Keys, plans.Keys);
        Assert.Null(slot.Plans);

        // Those of the last compile could not be read ahead: this one decoded them, and the next need not.
        new HeldUnitKeptCompileCommitter(StageFixtures.Silent<IUnitKeptCompileCommitter>(), Held with { Plans = null }, served, slot).Commit("units", next);
        Assert.Equal((next.Compile, Decoded, served.Keys), (slot.Plans!.Compile, slot.Plans.Plans, slot.Plans.Keys));
    }

    // As reading it back gives it, and only once its files are there.
    [Fact]
    public void TheServedCompileIsHeldOnceItIsKept()
    {
        var next = Guid.NewGuid();
        var kept = Held.Kept with { Compile = next, Plans = [new byte[] { 1 }], Program = [], Numbers = new(), Carried = new(Compile, true, true), TypeSymbols = [2], Units = Compile };
        var inputs = Held.Inputs with { Compile = next };
        HeldCompileSlot Slot() => new() { Read = Compile, Plans = new(next, Decoded), Inputs = { Last = inputs } };

        var slot = Slot();
        Assert.Throws<IOException>(() => Commit(slot, static () => throw new IOException("gone")));
        Assert.Equal((Compile, null), (slot.Read, slot.Compile));

        Commit(slot, () => Assert.Null(slot.Compile));
        Assert.Equal(next, slot.Read);
        Assert.Same(inputs, slot.Compile!.Inputs);
        Assert.Same(slot.Plans, slot.Compile.Plans);
        Assert.Same(slot.Functions!.Decoded, slot.Compile.Functions);
        Assert.Equal(ModelText.Of(new UnitKeptCompile([1], [], [], []) { Compile = next, TypeSymbols = [2], Units = Compile }), ModelText.Of(slot.Compile.Kept));

        // It is read back where anything of it is of another compile, or is not held.
        foreach (var other in new[] { Slot(), Slot(), Slot(), Slot(), Slot() }.Index())
        {
            if (other.Index == 0) other.Item.Plans = null;
            if (other.Index == 1) other.Item.Plans!.Compile = Compile;
            if (other.Index == 2) other.Item.Inputs.Last = null;
            if (other.Index == 3) other.Item.Inputs.Last = Held.Inputs;
            if (other.Index == 4) other.Item.Inputs.Last = new("others", CompilationInputs.Empty) { Compile = next };
            Commit(other.Item, static () => { });
            Assert.Equal((Compile, null), (other.Item.Read, other.Item.Compile));
        }

        void Commit(HeldCompileSlot slot, Action write) => new HoldingUnitKeptCompileCommitter(EmissionFixtures.Fake<IUnitKeptCompileCommitter>((_, arguments) =>
        {
            Assert.Equal(["units", kept], arguments!);
            write();
            return null;
        }), new CarriedFunctionIndexReader(slot, new KeptFunctionIndexReader()), slot).Commit("units", kept);
    }

    [Fact]
    public void TheCompilerUsesWhatIsHeldAndLeavesItsFiles()
    {
        using var services = new ServiceCollection().AddServedEdits(StageFixtures.Silent<IProjectFilesGuard>()).AddWorkAfterAnswer(new()).AddHeldCompile(Held, new()).AddNetWasmCompiler().BuildServiceProvider();

        Assert.IsType<HeldLastCompilationInputReader>(services.GetRequiredService<ILastCompilationInputReader>());
        Assert.IsType<HeldUnitKeptCompileLoader>(services.GetRequiredService<IUnitKeptCompileLoader>());
        Assert.IsType<HeldFunctionIndexReader>(services.GetRequiredService<IKeptFunctionIndexReader>());
        Assert.IsType<HeldPlanReader>(services.GetRequiredService<IKeptPlanReader>());
        Assert.IsType<HeldTypeRelationshipKeyCacheProvider>(services.GetRequiredService<ITypeRelationshipKeyCacheProvider>());
        Assert.IsType<HoldingUnitKeptCompileCommitter>(services.GetRequiredService<IUnitKeptCompileCommitter>());
        Assert.IsType<DeferredCompilationInputRecorder>(services.GetRequiredService<ICompilationInputRecorder>());
        Assert.IsType<DeferredKeptCompileWriter>(services.GetRequiredService<IKeptCompileWriter>());
    }

    // Any other compiler reads the disk, and writes its files before it is done.
    [Fact]
    public void AnotherCompilerHoldsNothing()
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();

        Assert.IsType<LastCompilationInputReader>(services.GetRequiredService<ILastCompilationInputReader>());
        Assert.IsType<FileUnitKeptCompileLoader>(services.GetRequiredService<IUnitKeptCompileLoader>());
        Assert.IsType<KeptFunctionIndexReader>(services.GetRequiredService<IKeptFunctionIndexReader>());
        Assert.IsType<KeptPlanReader>(services.GetRequiredService<IKeptPlanReader>());
        Assert.IsType<EmptyTypeRelationshipKeyCacheProvider>(services.GetRequiredService<ITypeRelationshipKeyCacheProvider>());
        Assert.IsType<CompilationInputRecorder>(services.GetRequiredService<ICompilationInputRecorder>());
        Assert.IsType<KeptCompileWriter>(services.GetRequiredService<IKeptCompileWriter>());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var services = new ServiceCollection();
        var writer = StageFixtures.Silent<IKeptCompileWriter>();
        var recorder = StageFixtures.Silent<ICompilationInputRecorder>();
        var plans = new HeldPlanReader(Held, new(), new Files(), new Decoder());
        Assert.Throws<ArgumentNullException>("held", () => new HeldLastCompilationInputReader(null!));
        Assert.Throws<ArgumentNullException>("held", () => new HeldUnitKeptCompileLoader(null!));
        Assert.Throws<ArgumentNullException>("held", () => new HeldFunctionIndexReader(null!));
        Assert.Throws<ArgumentNullException>("held", () => new HeldPlanReader(null!, new(), new Files(), new Decoder()));
        Assert.Throws<ArgumentNullException>("served", () => new HeldPlanReader(Held, null!, new Files(), new Decoder()));
        Assert.Throws<ArgumentNullException>("files", () => new HeldPlanReader(Held, new(), null!, new Decoder()));
        Assert.Throws<ArgumentNullException>("decoder", () => new HeldPlanReader(Held, new(), new Files(), null!));
        Assert.Throws<ArgumentNullException>("kept", () => plans.Read(null!, StageFixtures.Inputs, ValidationTestData.Methods(), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>("inputs", () => plans.Read(Held.Kept, null!, ValidationTestData.Methods(), ValidationTestData.Fields()));
        Assert.Throws<ArgumentNullException>("files", () => new HeldUnitKeptCompileCommitter(null!, Held, new(), new()));
        Assert.Throws<ArgumentNullException>("held", () => new HeldUnitKeptCompileCommitter(StageFixtures.Silent<IUnitKeptCompileCommitter>(), null!, new(), new()));
        Assert.Throws<ArgumentNullException>("served", () => new HeldUnitKeptCompileCommitter(StageFixtures.Silent<IUnitKeptCompileCommitter>(), Held, null!, new()));
        Assert.Throws<ArgumentNullException>("slot", () => new HeldUnitKeptCompileCommitter(StageFixtures.Silent<IUnitKeptCompileCommitter>(), Held, new(), null!));
        Assert.Throws<ArgumentNullException>("kept", () => new HeldUnitKeptCompileCommitter(StageFixtures.Silent<IUnitKeptCompileCommitter>(), Held, new(), new()).Commit("units", null!));
        Assert.Throws<ArgumentNullException>("plans", () => new HeldPlans(Compile, null!));
        Assert.Throws<ArgumentNullException>("served", () => new HeldTypeRelationshipKeyCacheProvider(null!));
        Assert.Throws<ArgumentNullException>("slot", () => new HeldCompileTaker(null!, new Ids()));
        Assert.Throws<ArgumentNullException>("ids", () => new HeldCompileTaker(new(), null!));
        Assert.Throws<ArgumentNullException>("files", () => new DeferredKeptCompileWriter(null!, new()));
        Assert.Throws<ArgumentNullException>("work", () => new DeferredKeptCompileWriter(writer, null!));
        Assert.Throws<ArgumentNullException>("files", () => new DeferredCompilationInputRecorder(null!, new()));
        Assert.Throws<ArgumentNullException>("work", () => new DeferredCompilationInputRecorder(recorder, null!));
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddWorkAfterAnswer(new()));
        Assert.Throws<ArgumentNullException>("work", () => services.AddWorkAfterAnswer(null!));
        Assert.Throws<ArgumentNullException>("services", () => ((IServiceCollection)null!).AddHeldCompile(Held, new()));
        Assert.Throws<ArgumentNullException>("held", () => services.AddHeldCompile(null!, new()));
        Assert.Throws<ArgumentNullException>("slot", () => services.AddHeldCompile(Held, null!));
        var committer = StageFixtures.Silent<IUnitKeptCompileCommitter>();
        Assert.Throws<ArgumentNullException>("files", () => new HoldingUnitKeptCompileCommitter(null!, new KeptFunctionIndexReader(), new()));
        Assert.Throws<ArgumentNullException>("functions", () => new HoldingUnitKeptCompileCommitter(committer, null!, new()));
        Assert.Throws<ArgumentNullException>("slot", () => new HoldingUnitKeptCompileCommitter(committer, new KeptFunctionIndexReader(), null!));
        Assert.Throws<ArgumentNullException>("kept", () => new HoldingUnitKeptCompileCommitter(committer, new KeptFunctionIndexReader(), new()).Commit("units", null!));
        Assert.Throws<ArgumentNullException>("kept", () => new KeptFunctionIndexReader().Read(null!));
        Assert.Throws<ArgumentNullException>("kept", () => new KeptPlanReader(new RecordingDefinitionsFactory()).Read(null!, StageFixtures.Inputs, ValidationTestData.Methods(), ValidationTestData.Fields()));
    }

    private sealed class Files : IUnitKeptPlanLoader
    {
        public List<(string, Guid)> Loads { get; } = [];
        public bool IsGone { get; set; }

        public ImmutableArray<ReadOnlyMemory<byte>> Load(string location, Guid compile)
        {
            Loads.Add((location, compile));
            return IsGone ? [] : [new byte[] { 7 }];
        }
    }

    private sealed class Decoder : IKeptPlanReader
    {
        public List<byte> Bytes { get; } = [];
        public ProgramNumbers? Numbers { get; private set; }

        public UnitPlans? Read(UnitKeptCompile kept, CompilationInputObservation inputs, IMethodRepository methods, IFieldRepository fields)
        {
            foreach (var piece in kept.Plans) Bytes.AddRange(piece.Span);
            Numbers = kept.Numbers;
            return Decoded;
        }
    }

    private sealed class Ids : IKeptCompileIdReader
    {
        public Guid? Kept { get; set; }

        public Guid? Read(string location)
        {
            Assert.Equal("units", location);
            return Kept;
        }
    }
}
