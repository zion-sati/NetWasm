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

public sealed class HeldCompileReaderTests
{
    private static readonly Guid Compile = Guid.NewGuid();
    private static readonly LastCompilationInputs Last = new("units", CompilationInputs.Empty) { Compile = Compile };
    private static readonly UnitKeptCompile Kept = new([1], [], [new byte[] { 7 }], [2]) { Compile = Compile };
    private static readonly UnitPlans Plans = new(null!, null!, null!);
    private static readonly IDefinitionAssigner Assigned = StageFixtures.Silent<IDefinitionAssigner>();

    // Their bytes are not kept beside the decoded plans.
    [Fact]
    public void HoldsTheLastCompileAsTheNextOneReadsIt()
    {
        var held = Read(Last, Kept)!;

        Assert.Same(Last, held.Inputs);
        Assert.Equal([1], held.Kept.Module);
        Assert.Equal([2], held.Kept.Facts);
        Assert.Empty(held.Kept.Plans);
        Assert.NotNull(held.Functions);
        Assert.Same(Plans, held.Plans);
    }

    // Plans name the definitions they are read with, and those are the next compile's by now.
    [Theory]
    [InlineData(AssemblyInputChange.Unchanged, 1)]
    [InlineData(AssemblyInputChange.BodiesChanged, 0)]
    [InlineData(AssemblyInputChange.Extended, 0)]
    public void PlansAreHeldOverTheAssembliesOfTheirCompileAlone(AssemblyInputChange change, int removed)
    {
        var held = Read(Last, Kept, change, removed)!;

        Assert.Null(held.Plans);
        Assert.Same(Last, held.Inputs);
    }

    [Fact]
    public void NothingIsHeldOfACompileThatIsNotWhole()
    {
        Assert.Null(Read(null, Kept));
        Assert.Null(Read(Last, null));
        Assert.Null(Read(Last, Kept with { Compile = Guid.NewGuid() }));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var inputs = StageFixtures.Silent<ILastCompilationInputReader>();
        var compiles = StageFixtures.Silent<IUnitKeptCompileLoader>();
        var functions = new KeptFunctionIndexReader();
        var definitions = StageFixtures.Silent<IKeptDefinitionSelector>();
        var metadata = StageFixtures.Silent<IProgramMetadataOpener>();
        var changes = StageFixtures.Silent<ICompilationInputDetector>();
        var methods = StageFixtures.Silent<IMethodRepositoryFactory>();
        var fields = StageFixtures.Silent<IFieldRepositoryFactory>();
        var plans = new KeptPlanReader();
        Assert.Throws<ArgumentNullException>("inputs", () => new HeldCompileReader(null!, compiles, functions, definitions, metadata, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("keptCompiles", () => new HeldCompileReader(inputs, null!, functions, definitions, metadata, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("functions", () => new HeldCompileReader(inputs, compiles, null!, definitions, metadata, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("definitions", () => new HeldCompileReader(inputs, compiles, functions, null!, metadata, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("metadata", () => new HeldCompileReader(inputs, compiles, functions, definitions, null!, changes, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("changes", () => new HeldCompileReader(inputs, compiles, functions, definitions, metadata, null!, methods, fields, plans));
        Assert.Throws<ArgumentNullException>("methods", () => new HeldCompileReader(inputs, compiles, functions, definitions, metadata, changes, null!, fields, plans));
        Assert.Throws<ArgumentNullException>("fields", () => new HeldCompileReader(inputs, compiles, functions, definitions, metadata, changes, methods, null!, plans));
        Assert.Throws<ArgumentNullException>("plans", () => new HeldCompileReader(inputs, compiles, functions, definitions, metadata, changes, methods, fields, null!));
        Assert.Throws<ArgumentNullException>("options",
            () => new HeldCompileReader(inputs, compiles, functions, definitions, metadata, changes, methods, fields, plans).Read(null!));
    }

    private static HeldCompile? Read(LastCompilationInputs? last, UnitKeptCompile? kept, AssemblyInputChange change = AssemblyInputChange.Unchanged, int removed = 0)
    {
        var lease = new Lease();
        var held = new HeldCompileReader(
            EmissionFixtures.Fake<ILastCompilationInputReader>((_, _) => last),
            EmissionFixtures.Fake<IUnitKeptCompileLoader>((_, arguments) => arguments![0] is "units" ? kept : null),
            new KeptFunctionIndexReader(),
            EmissionFixtures.Fake<IKeptDefinitionSelector>((_, arguments) => ReferenceEquals(arguments![1], last) ? Assigned : null),
            // With the definitions that the next compile gives the assemblies.
            EmissionFixtures.Fake<IProgramMetadataOpener>((_, arguments) => ReferenceEquals(arguments![1], Assigned) ? lease : null),
            EmissionFixtures.Fake<ICompilationInputDetector>((_, _) => StageFixtures.Inputs with { Changes = new([new("App", change, [])], removed) }),
            EmissionFixtures.Fake<IMethodRepositoryFactory>((_, _) => ValidationTestData.Methods()),
            EmissionFixtures.Fake<IFieldRepositoryFactory>((_, _) => ValidationTestData.Fields()),
            EmissionFixtures.Fake<IKeptPlanReader>((_, arguments) => ReferenceEquals(arguments![0], kept) && !lease.IsDisposed ? Plans : null))
            .Read(EmissionFixtures.Options);
        Assert.Equal(held is not null, lease.IsDisposed);
        return held;
    }

    private sealed class Lease : IMetadataCompilationLease
    {
        public MetadataCompilationSnapshot Snapshot => EmissionFixtures.Snapshot;
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
