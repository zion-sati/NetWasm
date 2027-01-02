// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class LastPlanReaderTests
{
    private static readonly Guid Compile = Guid.NewGuid();
    private static readonly LastCompilationInputs Last = new("units", CompilationInputs.Empty) { Compile = Compile };
    private static readonly UnitKeptCompile Kept = new([1], [], [new byte[] { 7 }], [2]) { Compile = Compile };
    private static readonly UnitPlans Plans = new(null!, null!, null!);
    private static readonly IDefinitionAssigner Assigned = StageFixtures.Silent<IDefinitionAssigner>();

    // Plans name the definitions they are read with, and those are the next compile's by now.
    [Theory]
    [InlineData(AssemblyInputChange.Unchanged, 0, true)]
    [InlineData(AssemblyInputChange.Unchanged, 1, false)]
    [InlineData(AssemblyInputChange.BodiesChanged, 0, false)]
    [InlineData(AssemblyInputChange.Extended, 0, false)]
    public void PlansAreDecodedOverTheAssembliesOfTheirCompileAlone(AssemblyInputChange change, int removed, bool isDecoded)
    {
        var held = Decode(change, removed, Plans);

        Assert.Equal(isDecoded ? (Compile, Plans) : ((Guid, UnitPlans)?)null, held is null ? null : (held.Compile, held.Plans));
    }

    // They are of another format.
    [Fact]
    public void PlansThatCannotBeDecodedAreNotHeld() => Assert.Null(Decode(AssemblyInputChange.Unchanged, 0, null));

    [Fact]
    public void PlansAreDecodedOnceForEachCompile()
    {
        var slot = new HeldCompileSlot();
        List<HeldPlans?> decoded = [];
        // The old ones are let go first, since both would take twice the memory.
        var reader = new HeldLastPlanReader(slot, EmissionFixtures.Fake<ILastPlanReader>((_, arguments) =>
        {
            Assert.Null(slot.Plans);
            Assert.Equal((EmissionFixtures.Options, Last), (arguments![0], arguments[1]));
            decoded.Add(decoded.Count == 2 ? null : new(((UnitKeptCompile)arguments[2]!).Compile, Plans));
            return decoded[^1];
        }));

        var first = reader.Read(EmissionFixtures.Options, Last, Kept);
        Assert.Same(Assert.Single(decoded), first);
        Assert.Same(first, reader.Read(EmissionFixtures.Options, Last, Kept));
        Assert.Single(decoded);

        // An edit of bodies gave them its own ID.
        var next = Kept with { Compile = Guid.NewGuid() };
        first!.Compile = next.Compile;
        Assert.Same(first, reader.Read(EmissionFixtures.Options, Last, next));
        Assert.Single(decoded);

        Assert.Equal(Compile, reader.Read(EmissionFixtures.Options, Last, Kept)!.Compile);
        Assert.Same(decoded[1], slot.Plans);
        Assert.Null(reader.Read(EmissionFixtures.Options, Last, next));
        Assert.Null(slot.Plans);
        Assert.Equal(3, decoded.Count);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var definitions = StageFixtures.Silent<IKeptDefinitionSelector>();
        var metadata = StageFixtures.Silent<IProgramMetadataOpener>();
        var changes = StageFixtures.Silent<ICompilationInputDetector>();
        var methods = StageFixtures.Silent<IMethodRepositoryFactory>();
        var fields = StageFixtures.Silent<IFieldRepositoryFactory>();
        var plans = new KeptPlanReader(new RecordingDefinitionsFactory());
        Assert.Throws<ArgumentNullException>("definitions", () => new LastPlanDecoder(null!, metadata, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("metadata", () => new LastPlanDecoder(definitions, null!, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("changes", () => new LastPlanDecoder(definitions, metadata, null!, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("methods", () => new LastPlanDecoder(definitions, metadata, changes, null!, fields, plans));
        Assert.Throws<ArgumentNullException>("fields", () => new LastPlanDecoder(definitions, metadata, changes, methods, null!, plans));
        Assert.Throws<ArgumentNullException>("plans", () => new LastPlanDecoder(definitions, metadata, changes, methods, fields, null!));
        var decoder = new LastPlanDecoder(definitions, metadata, changes, methods, fields, plans);
        Assert.Throws<ArgumentNullException>("options", () => decoder.Read(null!, Last, Kept));
        Assert.Throws<ArgumentNullException>("last", () => decoder.Read(EmissionFixtures.Options, null!, Kept));
        Assert.Throws<ArgumentNullException>("kept", () => decoder.Read(EmissionFixtures.Options, Last, null!));
        Assert.Throws<ArgumentNullException>("slot", () => new HeldLastPlanReader(null!, decoder));
        Assert.Throws<ArgumentNullException>("decoder", () => new HeldLastPlanReader(new(), null!));
        Assert.Throws<ArgumentNullException>("kept", () => new HeldLastPlanReader(new(), decoder).Read(EmissionFixtures.Options, Last, null!));
    }

    private static HeldPlans? Decode(AssemblyInputChange change, int removed, UnitPlans? plans)
    {
        var lease = new Lease();
        var held = new LastPlanDecoder(
            EmissionFixtures.Fake<IKeptDefinitionSelector>((_, arguments) => ReferenceEquals(arguments![1], Last) ? Assigned : null),
            // With the definitions that the next compile gives the assemblies.
            EmissionFixtures.Fake<IProgramMetadataOpener>((_, arguments) => ReferenceEquals(arguments![1], Assigned) ? lease : null),
            EmissionFixtures.Fake<ICompilationInputDetector>((_, _) => StageFixtures.Inputs with { Changes = new([new("App", change, [])], removed) }),
            EmissionFixtures.Fake<IMethodRepositoryFactory>((_, _) => ValidationTestData.Methods()),
            EmissionFixtures.Fake<IFieldRepositoryFactory>((_, _) => ValidationTestData.Fields()),
            EmissionFixtures.Fake<IKeptPlanReader>((_, arguments) => ReferenceEquals(arguments![0], Kept) && !lease.IsDisposed ? plans : null))
            .Read(EmissionFixtures.Options, Last, Kept);
        Assert.True(lease.IsDisposed);
        return held;
    }

    private sealed class Lease : IMetadataCompilationLease
    {
        public MetadataCompilationSnapshot Snapshot => EmissionFixtures.Snapshot;
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
