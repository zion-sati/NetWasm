// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationKeeperTests
{
    private readonly List<object?[]> _kept = [];
    private readonly List<object?[]> _recorded = [];
    private readonly List<object?[]> _dropped = [];

    // The inputs are recorded with the cutoff's account where there are both.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheInputsAreRecordedWithTheCutoffsAccount(bool observed, bool cutoff)
    {
        Keep(observed ? StageFixtures.Inputs : null, cutoff ? new(null, 0, "declined\n") : null, null);

        var inputs = Assert.Single(_recorded)[0];
        Assert.Equal(observed ? StageFixtures.Inputs.Report + (cutoff ? "declined\n" : "") : null,
            (inputs as CompilationInputObservation)?.Report);
        Assert.Empty(_kept);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("units", false)]
    [InlineData("units", true)]
    public void ACompileWithUnitsIsKeptOnceItsFactsAreKnown(string? directory, bool emitted)
    {
        using var units = new CompiledUnitState(directory) { Kept = emitted ? new([1], [2], [], []) : null };

        Keep(null, null, units);

        if (directory is null || !emitted)
        {
            Assert.Empty(_kept);
            return;
        }
        var kept = Assert.Single(_kept);
        Assert.Equal("units", kept[0]);
        var compile = Assert.IsType<Func<UnitKeptCompile>>(kept[1])();
        Assert.Equal([1], compile.Module);
        Assert.NotEmpty(compile.Facts);
        Assert.Empty(_dropped);
    }

    // The last compile's place goes to none, since the inputs recorded are this one's.
    [Theory]
    [InlineData(null)]
    [InlineData("units")]
    public void ACompileThatCouldNotBeKeptIsDropped(string? directory)
    {
        using var units = new CompiledUnitState(directory) { KeepObstacle = "it is too large" };

        Keep(null, null, units);

        Assert.Empty(_kept);
        Assert.Equal(directory is null ? [] : [["units", "it is too large"]], _dropped);
    }

    // Nothing waits in a program that starts again.
    [Theory]
    [InlineData(null, false)]
    [InlineData("the edit changed a type", true)]
    public void TheInputsAreRecordedWithWhetherTheProgramStartsAgain(string? reason, bool startsAgain)
    {
        Keep(StageFixtures.Inputs, null, null, reason);

        Assert.Equal(startsAgain, Assert.IsType<CompilationInputObservation>(Assert.Single(_recorded)[0]).StartsAgain);
    }

    private void Keep(CompilationInputObservation? inputs, EarlyCutoffEmission? cutoff, CompiledUnitState? units, string? restart = null) => new CompilationKeeper(
        StageFixtures.Recording<ICompilationInputRecorder>(_recorded),
        StageFixtures.Recording<IKeptCompileWriter>(_kept), StageFixtures.Recording<IKeptCompileDropper>(_dropped), new CompilationOptionsFingerprinter()).Keep(EmissionFixtures.Options, inputs, cutoff, units,
        StageFixtures.Program, new([1], StageFixtures.Manifest, 96) { RestartReason = restart }, new([], [], [4]));
}
