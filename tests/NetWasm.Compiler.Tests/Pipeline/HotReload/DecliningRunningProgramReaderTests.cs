// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class DecliningRunningProgramReaderTests
{
    private static readonly EarlyCutoffRequest Request = new(null!, null!, null!, null!);

    [Fact]
    public void WhatTheReaderFindsIsPassedOn() => Assert.Equal("no earlier compile", Obstacle(null));

    // The compile of a program that takes edits never fails for what is left of the last one.
    [Fact]
    public void WhatCannotBeReadStartsTheAppAgain()
    {
        Assert.Equal("Plain.Later was removed, and the app still has it",
            Obstacle(new RemovedDefinitionException(new(0x06000004, "Later", 0x02000002, "Plain"))));
        Assert.Equal("the last compile does not answer: no layout", Obstacle(new UnitReplayMissException("no layout")));
        Assert.Equal("the kept compile is damaged: A unit record is corrupt.", Obstacle(new InvalidDataException("A unit record is corrupt.")));
    }

    [Fact]
    public void AnyOtherFailureIsTheCompiles()
    {
        var failure = new InvalidOperationException("broken");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => Obstacle(failure)));
        Assert.Throws<ArgumentNullException>("inner", () => new DecliningRunningProgramReader(null!));
    }

    private static string? Obstacle(Exception? failure)
    {
        Assert.False(new DecliningRunningProgramReader(new Reader(failure)).Read(Request).Holds(out _, out var obstacle));
        return obstacle;
    }

    private sealed class Reader(Exception? failure) : IRunningProgramReader
    {
        public CutoffFinding<RunningProgram> Read(EarlyCutoffRequest request)
        {
            Assert.Same(Request, request);
            return failure is null ? CutoffFinding<RunningProgram>.Blocked("no earlier compile") : throw failure;
        }
    }
}
