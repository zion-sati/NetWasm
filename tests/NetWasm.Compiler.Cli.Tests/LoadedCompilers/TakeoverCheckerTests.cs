// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// The rows of the second table in SHAPE_EDIT_DESIGN.md, "Ending it from outside".
public sealed class TakeoverCheckerTests
{
    private static readonly LoadedCompilerNote Asked = new("0123456789abcdef0123456789abcdef", new(7, DateTime.UnixEpoch, "nwc"));
    private readonly World _world = new();

    [Fact]
    public void OneWhoseFileIsThereFailed()
    {
        _world.File = File(Asked);

        Assert.False(IsTakenOver());

        Assert.Equal(["wait", "read"], _world.Did);
    }

    [Fact]
    public void WithoutItsFileItWasTakenOver() => Assert.True(IsTakenOver());

    [Fact]
    public void ADamagedFileIsNotItsFile()
    {
        _world.File = new([], null, null);

        Assert.True(IsTakenOver());
    }

    // The compile that comes next stops there.
    [Fact]
    public void WhatCannotBeReadTellsNothing()
    {
        _world.File = new(null, null, null);

        Assert.False(IsTakenOver());
    }

    [Theory]
    [InlineData("00000000000000000000000000000000", 7, 0, "nwc")]
    [InlineData("0123456789abcdef0123456789abcdef", 8, 0, "nwc")]
    [InlineData("0123456789abcdef0123456789abcdef", 7, 1, "nwc")]
    [InlineData("0123456789abcdef0123456789abcdef", 7, 0, "other")]
    public void AnyDifferenceIsAnotherBuilds(string name, int id, int seconds, string program)
    {
        _world.File = File(new(name, new(id, DateTime.UnixEpoch.AddSeconds(seconds), program)));

        Assert.True(IsTakenOver());
    }

    // Its pipe is closed, or it is stuck. It may write until it has ended, and another build may take its file until then.
    [Fact]
    public void TheFileIsReadOnceTheProcessHasEnded()
    {
        _world.File = File(Asked);
        _world.Runs = true;
        _world.WhenEnded = () => _world.File = null;

        Assert.True(IsTakenOver());

        Assert.Equal(["wait", "say why", "end", "wait", "read"], _world.Did);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("exits", () => new TakeoverChecker(null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("ender", () => new TakeoverChecker(_world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("files", () => new TakeoverChecker(_world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("reasons", () => new TakeoverChecker(_world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("asked", () => new TakeoverChecker(_world, _world, _world, _world).IsTakenOver(null!, "note"));
    }

    private static LoadedCompilerNoteFile File(LoadedCompilerNote note) => new([1], note, null);

    private bool IsTakenOver() => new TakeoverChecker(_world, _world, _world, _world).IsTakenOver(Asked, "note");

    private sealed class World : IProcessExitWaiter, IProcessEnder, ILoadedCompilerNoteFileReader, IEndReasonWriter
    {
        public bool Runs { get; set; }
        public Action? WhenEnded { get; set; }
        public LoadedCompilerNoteFile? File { get; set; }
        public List<string> Did { get; } = [];

        public bool Wait(RunningProcess process, TimeSpan limit)
        {
            Assert.Equal(Asked.Process, process);
            Did.Add("wait");
            return !Runs;
        }

        public void End(RunningProcess process)
        {
            Assert.Equal(Asked.Process, process);
            Did.Add("end");
            Runs = false;
            WhenEnded?.Invoke();
        }

        public void Write(string notePath, string reason)
        {
            Assert.Equal(("note", EndReason.NoAnswer), (notePath, reason));
            Did.Add("say why");
        }

        public LoadedCompilerNoteFile? Read(string path)
        {
            Assert.Equal("note", path);
            Did.Add("read");
            return File;
        }
    }
}
