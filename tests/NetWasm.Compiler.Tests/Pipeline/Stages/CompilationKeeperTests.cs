// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationKeeperTests
{
    private static readonly ReadOnlyMemory<byte> KeptProgram = new byte[] { 7 };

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
        Assert.Equal([KeptProgram], compile.Program);
        Assert.Empty(_dropped);
    }

    [Fact]
    public void AProgramThatNamesModulesIsKeptWithTheMethodsWhoseCallsNameThem()
    {
        using var units = new CompiledUnitState("units") { Kept = new([1], [2], [], []) };

        Keep(null, null, units);
        Keep(null, null, units, null, new HostInteropModuleImport("module", "url", "caller"));

        Assert.Equal([[], ["wrapper"]], _kept.Select(static kept => KeptCompilationFacts.Read(((Func<UnitKeptCompile>)kept[1]!)())!.ModuleNamingMethods.ToArray()));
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

    [Theory]
    [InlineData(null, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TheInputsAreRecordedWithWhetherTheLastCompileDeclined(bool? served, bool declined)
    {
        Keep(StageFixtures.Inputs, served switch
        {
            null => null,
            true => new EarlyCutoffEmission([1], 1, "served"),
            false => EarlyCutoffEmission.Declined("the edit adds a type", "it changes more than the code of methods"),
        }, null);

        Assert.Equal(declined, Assert.IsType<CompilationInputObservation>(Assert.Single(_recorded)[0]).IsDeclined);
    }

    private void Keep(CompilationInputObservation? inputs, EarlyCutoffEmission? cutoff, CompiledUnitState? units, string? restart = null, params ImmutableArray<HostInteropModuleImport> modules) => new CompilationKeeper(
        StageFixtures.Recording<ICompilationInputRecorder>(_recorded),
        StageFixtures.Recording<IKeptCompileWriter>(_kept), StageFixtures.Recording<IKeptCompileDropper>(_dropped), new CompilationOptionsFingerprinter(),
        EmissionFixtures.Fake<IJSHostModuleImportFinder>(static (_, _) => new JSHostModuleImports([], ["wrapper"])),
        EmissionFixtures.Fake<IKeptProgramRecorder>(static (_, _) => ImmutableArray.Create(KeptProgram))).Keep(EmissionFixtures.Options, inputs, cutoff, units,
        StageFixtures.Program, new([1], StageFixtures.Manifest with { ModuleImports = modules }, 96) { RestartReason = restart }, StageFixtures.Emission);
}
