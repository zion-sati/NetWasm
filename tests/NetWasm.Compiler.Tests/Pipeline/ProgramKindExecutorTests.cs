// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline;

public sealed class ProgramKindExecutorTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void EachProgramGoesToThePipelineOfItsKind(bool barebones, bool served)
    {
        var (ordinary, other) = (new List<object?[]>(), new List<object?[]>());
        var options = EmissionFixtures.Options with { Barebones = barebones };

        new ProgramKindExecutor(StageFixtures.Recording<ICompilationPipelineExecutor>(ordinary), StageFixtures.Recording<ICompilationPipelineExecutor>(other))
            .Execute(options, served);

        Assert.Equal([options, served], Assert.Single(barebones ? other : ordinary));
        Assert.Empty(barebones ? ordinary : other);
    }

    [Fact]
    public void NeedsBothPipelinesAndOptions()
    {
        var pipeline = StageFixtures.Silent<ICompilationPipelineExecutor>();

        Assert.Throws<ArgumentNullException>("ordinary", () => new ProgramKindExecutor(null!, pipeline));
        Assert.Throws<ArgumentNullException>("barebones", () => new ProgramKindExecutor(pipeline, null!));
        Assert.Throws<ArgumentNullException>("options", () => new ProgramKindExecutor(pipeline, pipeline).Execute(null!));
    }
}
