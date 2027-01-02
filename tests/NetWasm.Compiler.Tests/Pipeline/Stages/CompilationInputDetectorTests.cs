// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationInputDetectorTests
{
    private static readonly CompilerOptions Options = EmissionFixtures.Options with
    {
        CompiledUnits = true,
        IntermediateOutputPath = "obj",
        Optimization = FinalWasmOptimization.O0,
    };

    private static readonly LastCompilationInputs Last = new("obj", new([])) { Compile = Guid.NewGuid() };

    private static readonly Guid Compile = Guid.NewGuid();

    private static readonly CompilationInputs Current = new([]);

    private static readonly CompilationInputChanges Changes = new([], 1);

    private static readonly ImmutableArray<OlderImage> Older = [new("App", new(1, 2), [3], [0x02000004])];

    private readonly StageCapabilities _capabilities = new();

    [Fact]
    public void ComparesTheInputsWithTheLastCompiles()
    {
        var observation = Detector().Detect(Options with { HotReloadAssemblies = ["App"] }, EmissionFixtures.Snapshot, Last);

        Assert.Equal("obj", observation.Directory);
        Assert.Equal((Compile, Last.Compile), (observation.Compile, observation.LastCompile));
        Assert.Same(Last.Inputs, observation.Previous);
        Assert.Equal(Current with { OlderImages = Older }, observation.Current);
        Assert.Equal([Last.Inputs, Current], _capabilities.ArgumentsOf<IOlderImageKeeper>());
        Assert.Same(Changes, observation.Changes);
        var read = _capabilities.ArgumentsOf<ICompilationInputReader>();
        Assert.Equal([EmissionFixtures.Snapshot, Last.Inputs], read[..2]);
        Assert.Equal(["App"], Assert.IsType<IReadOnlySet<string>>(read[2], exactMatch: false));
        Assert.Equal([Last.Inputs, Current], _capabilities.ArgumentsOf<ICompilationInputComparer>());
        Assert.Matches(@"^one removed\nread in [0-9]+\.[0-9] ms\n$", observation.Report);
    }

    public static TheoryData<ManagedOptimizationMode, bool?, bool> Modes() => new()
    {
        { ManagedOptimizationMode.Development, null, true },
        { ManagedOptimizationMode.Speed, null, false },
        { ManagedOptimizationMode.Size, null, false },
        { ManagedOptimizationMode.Development, true, true },
        { ManagedOptimizationMode.Development, false, false },
    };

    // Only then can an edited method's facts be derived from it alone. Overrides that name the defaults are none.
    [Theory]
    [MemberData(nameof(Modes))]
    public void MethodsAreAnalyzedAloneInTheDevelopmentModeWithoutOverrides(
        ManagedOptimizationMode mode, bool? overridesAreDefaults, bool alone)
    {
        var options = Options with
        {
            Optimization = FinalWasmOptimization.O2,
            OptimizationOverrides = overridesAreDefaults switch
            {
                null => null,
                true => new WasmOptimizationOverrides(),
                false => new WasmOptimizationOverrides(ManagedInliningHints.Preserve),
            },
        };

        Assert.Equal(alone, Detector(mode).Detect(options, EmissionFixtures.Snapshot, Last).MethodLocalAnalysis);
        Assert.Equal([FinalWasmOptimization.O2], _capabilities.ArgumentsOf<IManagedOptimizationModeResolver>());
    }

    [Fact]
    public void NeedsOptionsAndMetadata()
    {
        Assert.Throws<ArgumentNullException>(() => Detector().Detect(null!, EmissionFixtures.Snapshot, Last));
        Assert.Throws<ArgumentNullException>(() => Detector().Detect(Options, null!, Last));
        Assert.Throws<ArgumentNullException>(() => Detector().Detect(Options, EmissionFixtures.Snapshot, null!));
    }

    private CompilationInputDetector Detector(ManagedOptimizationMode mode = ManagedOptimizationMode.Development) =>
        new(_capabilities.Of<ICompilationInputReader>(Current), _capabilities.Of<ICompilationInputComparer>(Changes), _capabilities.Of<IOlderImageKeeper>(Older), _capabilities.Of<IInputChangeReportWriter>("one removed\n"),
            _capabilities.Of<IManagedOptimizationModeResolver>(mode), _capabilities.Of<ICompileIdSource>(Compile));
}
