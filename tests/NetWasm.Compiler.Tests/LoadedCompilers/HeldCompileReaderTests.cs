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
    private static readonly HeldPlans Plans = new(Compile, new(null!, null!, null!));

    // Their bytes are not kept beside the decoded plans.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HoldsTheLastCompileAsTheNextOneReadsIt(bool hasPlans)
    {
        var held = Read(Last, Kept, hasPlans ? Plans : null)!;

        Assert.Same(Last, held.Inputs);
        Assert.Equal([1], held.Kept.Module);
        Assert.Equal([2], held.Kept.Facts);
        Assert.Empty(held.Kept.Plans);
        Assert.NotNull(held.Functions);
        Assert.Same(hasPlans ? Plans : null, held.Plans);
    }

    [Fact]
    public void NothingIsHeldOfACompileThatIsNotWhole()
    {
        Assert.Null(Read(null, Kept, Plans));
        Assert.Null(Read(Last, null, Plans));
        Assert.Null(Read(Last, Kept with { Compile = Guid.NewGuid() }, Plans));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var inputs = StageFixtures.Silent<ILastCompilationInputReader>();
        var compiles = StageFixtures.Silent<IUnitKeptCompileLoader>();
        var functions = new KeptFunctionIndexReader();
        var plans = StageFixtures.Silent<ILastPlanReader>();
        Assert.Throws<ArgumentNullException>("inputs", () => new HeldCompileReader(null!, compiles, functions, plans));
        Assert.Throws<ArgumentNullException>("keptCompiles", () => new HeldCompileReader(inputs, null!, functions, plans));
        Assert.Throws<ArgumentNullException>("functions", () => new HeldCompileReader(inputs, compiles, null!, plans));
        Assert.Throws<ArgumentNullException>("plans", () => new HeldCompileReader(inputs, compiles, functions, null!));
        Assert.Throws<ArgumentNullException>("options", () => new HeldCompileReader(inputs, compiles, functions, plans).Read(null!));
    }

    private static HeldCompile? Read(LastCompilationInputs? last, UnitKeptCompile? kept, HeldPlans? plans) => new HeldCompileReader(
        EmissionFixtures.Fake<ILastCompilationInputReader>((_, _) => last),
        EmissionFixtures.Fake<IUnitKeptCompileLoader>((_, arguments) => arguments![0] is "units" ? kept : null),
        new KeptFunctionIndexReader(),
        // They are decoded from the bytes, which are still there.
        EmissionFixtures.Fake<ILastPlanReader>((_, arguments) => ReferenceEquals(arguments![1], last) && ReferenceEquals(arguments[2], kept) ? plans : null))
        .Read(EmissionFixtures.Options);
}
