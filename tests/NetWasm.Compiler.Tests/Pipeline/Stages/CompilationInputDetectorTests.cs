// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationInputDetectorTests
{
    private static readonly CompilerOptions Options = EmissionFixtures.Options with
    {
        CompiledUnits = true,
        IntermediateOutputPath = "obj",
        Optimization = FinalWasmOptimization.O0,
    };

    private static readonly CompilationInputs Current = new([]);

    private static readonly CompilationInputChanges Changes = new([], 1);

    private readonly StageCapabilities _capabilities = new();

    // A compile that keeps no units has nothing to compare: it reads nothing.
    [Fact]
    public void ACompileThatKeepsNoUnitsDetectsNothing()
    {
        var detector = Detector(null);

        Assert.Null(detector.Detect(Options with { CompiledUnits = false }, EmissionFixtures.Snapshot));
        Assert.Null(detector.Detect(Options with { DiagnosticTracePath = "trace.txt" }, EmissionFixtures.Snapshot));
        Assert.Null(detector.Detect(Options with { IntermediateOutputPath = null }, EmissionFixtures.Snapshot));
        Assert.Null(detector.Detect(Options with { Barebones = true }, EmissionFixtures.Snapshot));
        Assert.Empty(_capabilities.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ComparesTheInputsWithTheLastCompilesOrWithNone(bool kept)
    {
        var observation = Detector(kept ? CompilationInputsFormat.Write(CompilationInputs.Empty) : null)
            .Detect(Options, EmissionFixtures.Snapshot)!;

        Assert.Equal("obj", observation.Directory);
        Assert.Equal(["obj"], _capabilities.ArgumentsOf<IUnitInputsLoader>());
        Assert.Equal(kept, !ReferenceEquals(CompilationInputs.Empty, observation.Previous));
        Assert.Empty(observation.Previous.Assemblies);
        Assert.Same(Current, observation.Current);
        Assert.Same(Changes, observation.Changes);
        Assert.Equal([EmissionFixtures.Snapshot, observation.Previous], _capabilities.ArgumentsOf<ICompilationInputReader>());
        Assert.Equal([observation.Previous, Current], _capabilities.ArgumentsOf<ICompilationInputComparer>());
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

        Assert.Equal(alone, Detector(null, mode).Detect(options, EmissionFixtures.Snapshot)!.MethodLocalAnalysis);
        Assert.Equal([FinalWasmOptimization.O2], _capabilities.ArgumentsOf<IManagedOptimizationModeResolver>());
    }

    [Fact]
    public void NeedsOptionsAndMetadata()
    {
        Assert.Throws<ArgumentNullException>(() => Detector(null).Detect(null!, EmissionFixtures.Snapshot));
        Assert.Throws<ArgumentNullException>(() => Detector(null).Detect(Options, null!));
    }

    private CompilationInputDetector Detector(byte[]? kept, ManagedOptimizationMode mode = ManagedOptimizationMode.Development) =>
        new(_capabilities.Of<ICompilationInputReader>(Current), _capabilities.Of<IUnitInputsLoader>(kept),
            _capabilities.Of<ICompilationInputComparer>(Changes), _capabilities.Of<IInputChangeReportWriter>("one removed\n"),
            _capabilities.Of<IManagedOptimizationModeResolver>(mode));
}
