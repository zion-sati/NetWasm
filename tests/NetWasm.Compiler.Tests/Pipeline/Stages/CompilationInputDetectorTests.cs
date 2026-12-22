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

    public static TheoryData<FinalWasmOptimization, bool?, bool> Levels() => new()
    {
        { FinalWasmOptimization.O0, null, true },
        { FinalWasmOptimization.None, null, true },
        { FinalWasmOptimization.O0, true, true },
        { FinalWasmOptimization.O0, false, false },
        { FinalWasmOptimization.Oz, null, false },
    };

    // Overrides that name the defaults are none.
    [Theory]
    [MemberData(nameof(Levels))]
    public void MethodsAreAnalyzedAloneAtO0WithoutOverrides(FinalWasmOptimization level, bool? overridesAreDefaults, bool alone)
    {
        var options = Options with
        {
            Optimization = level,
            OptimizationOverrides = overridesAreDefaults switch
            {
                null => null,
                true => new WasmOptimizationOverrides(),
                false => new WasmOptimizationOverrides(ManagedInliningHints.Preserve),
            },
        };

        Assert.Equal(alone, Detector(null).Detect(options, EmissionFixtures.Snapshot)!.MethodLocalAnalysis);
    }

    [Fact]
    public void NeedsOptionsAndMetadata()
    {
        Assert.Throws<ArgumentNullException>(() => Detector(null).Detect(null!, EmissionFixtures.Snapshot));
        Assert.Throws<ArgumentNullException>(() => Detector(null).Detect(Options, null!));
    }

    private CompilationInputDetector Detector(byte[]? kept) =>
        new(_capabilities.Of<ICompilationInputReader>(Current), _capabilities.Of<IUnitInputsLoader>(kept),
            _capabilities.Of<ICompilationInputComparer>(Changes), _capabilities.Of<IInputChangeReportWriter>("one removed\n"));
}
