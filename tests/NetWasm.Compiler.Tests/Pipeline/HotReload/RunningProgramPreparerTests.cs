// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningProgramPreparerTests
{
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(EmissionFixtures.App, "", "Shape", isValueType: false);
    private static readonly CliTypeIdentity Name = CliTypeIdentity.Named(EmissionFixtures.App, "", "Name", isValueType: false);
    private static readonly EarlyCutoffRequest Request = new(EmissionFixtures.Options, EmissionFixtures.Snapshot, StageFixtures.Prepared, StageFixtures.Inputs);

    // It may have objects and Type objects of all it had.
    [Fact]
    public void TheCompileKeepsTheRunningProgramsNumbersAndTypes()
    {
        var running = new RunningProgram([], "running", new() { NextFunction = 4 }, UnitKeptLayouts.None, []) { AllocatedTypes = [Shape], RuntimeTypes = [Name], CallableMethods = [EditedMethodFixtures.Method(2)] };

        Assert.True(Prepare(_ => (CutoffFinding<RunningProgram>)running).Holds(out var prepared, out _));

        Assert.Same(running, prepared.Running);
        Assert.Same(running.Numbers, prepared.Numbers);
        Assert.Equal([Shape], prepared.ReachabilityRoots.AllocatedTypes);
        Assert.Equal([Name], prepared.ReachabilityRoots.RuntimeTypes);
        Assert.Equal(running.CallableMethods, prepared.ReachabilityRoots.CallableMethods);
        Assert.Equal(StageFixtures.Prepared.ReachabilityRoots.Methods, prepared.ReachabilityRoots.Methods);
    }

    [Fact]
    public void AProgramThatCannotTakeAnEditSaysWhy()
    {
        Assert.False(Prepare(_ => CutoffFinding<RunningProgram>.Blocked("why")).Holds(out _, out var obstacle));
        Assert.Equal("why", obstacle);
    }

    // A file of the kept compile that another build cut short is no reason for this one to fail.
    [Fact]
    public void ADamagedCompileCannotTakeAnEdit()
    {
        Assert.False(Prepare(_ => throw new InvalidDataException("cut short")).Holds(out _, out var obstacle));
        Assert.StartsWith("the kept compile is damaged: ", obstacle, StringComparison.Ordinal);
        Assert.Contains("cut short", obstacle, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsCollaboratorAndRequest()
    {
        Assert.Throws<ArgumentNullException>("programs", () => new RunningProgramPreparer(null!));
        Assert.Throws<ArgumentNullException>("request", () => Preparer(static _ => null).Prepare(null!));
    }

    private static CutoffFinding<CompilationPreparation> Prepare(Func<EarlyCutoffRequest, object?> read) => Preparer(read).Prepare(Request);

    private static RunningProgramPreparer Preparer(Func<EarlyCutoffRequest, object?> read) =>
        new(EmissionFixtures.Fake<IRunningProgramReader>((_, arguments) => read((EarlyCutoffRequest)arguments[0]!)));
}
