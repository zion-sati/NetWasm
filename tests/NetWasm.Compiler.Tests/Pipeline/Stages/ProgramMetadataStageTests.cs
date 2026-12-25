// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class ProgramMetadataStageTests
{
    private readonly List<object?[]> _detected = [];

    // A compile that keeps nothing for the next has no last one to compare with.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyACompileWithInputsToCompareDetectsItsChanges(bool keeps)
    {
        var metadata = Read(StageFixtures.Run(EmissionFixtures.Options), keeps ? new("obj", CompilationInputs.Empty) : null);

        Assert.Same(EmissionFixtures.Snapshot, metadata.Snapshot);
        Assert.Equal(keeps ? StageFixtures.Inputs : null, metadata.Inputs);
        Assert.Equal(keeps ? 1 : 0, _detected.Count);
    }

    // A diagnostic's origin is named from the assemblies' paths, which only a host that gives origins needs.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssemblySourcesAreKeptForAHostThatGivesOrigins(bool origins)
    {
        var run = StageFixtures.Run(EmissionFixtures.Options with
        {
            ReferenceOrigins = origins ? [new("memory/app.dll", CompilationReferenceRole.Implementation)] : [],
        });
        run.AssemblySources = default;

        Read(run);

        Assert.Equal(!origins, run.AssemblySources.IsDefault);
    }

    private ProgramMetadata Read(CompilationRun run, LastCompilationInputs? last = null) => new ProgramMetadataStage(
        StageFixtures.Silent<ICompilationMetadataStage>(),
        StageFixtures.Recording<ICompilationInputDetector>(_detected, StageFixtures.Inputs),
        EmissionFixtures.Fake<ISymbolFormatterFactory>((_, _) => ValidationTestData.Symbols()),
        StageFixtures.Progress(), new CompilationRunCounter()).Read(run, EmissionFixtures.Snapshot, last);
}
