// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

// The rows of the table in SHAPE_EDIT_DESIGN.md, "Ending it from outside".
public sealed class LoadedCompilerEnderTests : IDisposable
{
    private const string NotePath = "obj/loaded-compiler.json";
    private static readonly DateTime Started = new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);
    private static readonly RunningProcess Compiler = new(7, Started, "/tools/nwc");
    private readonly LoadedCompilerNote _note = new(Guid.NewGuid().ToString("N"), Compiler);
    private readonly World _world = new();

    public LoadedCompilerEnderTests() => _world.File = new([1, 2, 3], _note, null);

    // No file, and a damaged one, which stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFileThatNamesNoneHoldsNobodyUp(bool isThere)
    {
        _world.File = isThere ? new([], null, null) : null;

        Assert.Null(End());

        Assert.Empty(_world.Did);
    }

    [Fact]
    public void NothingIsBuiltBesideAFileThatCannotBeRead()
    {
        _world.File = new(null, null, null);

        Assert.Equal("obj/loaded-compiler.json can't be read, so another compiler may be writing this project's files; end dotnet watch, or delete the file", End());

        Assert.Empty(_world.Did);
    }

    // Whether its process runs or not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NothingIsBuiltBesideAFileThatCannotBeDeleted(bool runs)
    {
        _world.Running = runs ? Compiler with { Program = null } : null;
        _world.KeepsFile = true;

        Assert.Equal("obj/loaded-compiler.json can't be deleted, so another compiler may be writing this project's files; end dotnet watch, and delete the file", End());

        Assert.Equal(["delete"], _world.Did);
    }

    // Whoever waits for its answer would take it for one that failed.
    [Fact]
    public void OneWhoseFileCannotBeDeletedIsNotKilled()
    {
        _world.KeepsFile = true;

        Assert.StartsWith("obj/loaded-compiler.json can't be deleted", End(), StringComparison.Ordinal);

        Assert.Equal(["ask End", "delete"], _world.Did);
    }

    // The process ended, or the number was given to one that is somebody else's: with another start, another program, or, where the
    // system does not tell its start, another program.
    [Theory]
    [InlineData(false, 0, null)]
    [InlineData(true, 3, "/tools/nwc")]
    [InlineData(true, 3, null)]
    [InlineData(true, 0, "/bin/cat")]
    [InlineData(true, null, "/bin/cat")]
    public void AStrangerIsLeftAlone(bool runs, int? seconds, string? program)
    {
        _world.Running = runs ? new(Compiler.Id, seconds is { } later ? Started.AddSeconds(later) : null, program) : null;

        Assert.Null(End());

        Assert.Equal(["delete"], _world.Did);
    }

    [Fact]
    public void OneThatIsAskedEndsByItself()
    {
        _world.WhenAsked = () => _world.Running = null;
        _world.Answer = new(LoadedCompilerAnswerKind.Ending);

        Assert.Null(End());

        Assert.Equal(["ask End", "wait", "delete"], _world.Did);
    }

    // It is in the middle of something, or stuck.
    [Theory]
    [InlineData(null)]
    [InlineData((int)LoadedCompilerAnswerKind.NotServed)]
    public void OneThatDoesNotSayItEndsIsEndedWithoutItsFile(int? answer)
    {
        _world.Answer = answer is { } kind ? new((LoadedCompilerAnswerKind)kind) : null;
        _world.WhenEnded = () => _world.Running = null;

        Assert.Null(End());

        Assert.Equal(["ask End", "delete", "end", "wait"], _world.Did);
    }

    [Fact]
    public void OneThatSaysItEndsAndDoesNotIsEnded()
    {
        _world.Answer = new(LoadedCompilerAnswerKind.Ending);
        _world.WhenEnded = () => _world.Running = null;

        Assert.Null(End());

        Assert.Equal(["ask End", "wait", "delete", "end", "wait"], _world.Did);
    }

    // Then no build may write the project's files.
    [Fact]
    public void OneThatStaysIsNamed()
    {
        _world.Answer = new(LoadedCompilerAnswerKind.Ending);

        Assert.Equal("process 7, which compiles this project for dotnet watch, does not end; end dotnet watch or that process, and build again", End());

        Assert.Equal(["ask End", "wait", "delete", "end", "wait", "put back"], _world.Did);
        // Though it used up each of the times.
        Assert.Equal(TimeSpan.FromSeconds(15), _world.Clock.Now);
    }

    // What the system does not tell of another user's process: Linux its program, macOS its start, Windows both, as Linux does where it
    // hides them. Nobody may ask or end such a one. Without its file it ends by itself.
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(true, false, 10)]
    [InlineData(false, true, 10)]
    [InlineData(false, false, 1)]
    [InlineData(false, false, 10)]
    public void OneWithOtherRightsEndsWithoutItsFile(bool tellsStart, bool tellsProgram, int seconds)
    {
        _world.Running = Told(tellsStart, tellsProgram);
        _world.IsPipeThere = true;
        _world.EndsAt = TimeSpan.FromSeconds(seconds);

        Assert.Null(End());

        Assert.Equal(seconds == 1 ? ["delete", "wait"] : ["delete", "wait", "tell 7", "wait"], _world.Did);
        Assert.Equal(TimeSpan.FromSeconds(seconds), _world.Clock.Now);
    }

    // It runs, by its start, by its program, or by its pipe.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void OneWithOtherRightsThatStaysGetsItsFileBack(bool tellsStart, bool tellsProgram, bool isPipeThere)
    {
        _world.Running = Told(tellsStart, tellsProgram);
        _world.IsPipeThere = isPipeThere;

        Assert.Equal("process 7, which compiles this project for dotnet watch with other rights, has not ended yet; build again, end dotnet watch, " +
            "or delete obj/loaded-compiler.json, after which the process ends by itself", End());

        Assert.Equal(["delete", "wait", "tell 7", "wait", "put back"], _world.Did);
        Assert.Equal(TimeSpan.FromSeconds(10), _world.Clock.Now);
    }

    // Nothing says that it is the loaded compiler. On Windows it has no pipe any more, or never had one.
    [Fact]
    public void OneThatNothingIsKnownOfHoldsTheBuildUpOnce()
    {
        _world.Running = Told(start: false, program: false);

        Assert.Null(End());

        Assert.Equal(["delete", "wait", "tell 7", "wait"], _world.Did);
    }

    // It ended after the last look, and its number may be another's by now.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneThatEndsAtTheLastMomentHasEnded(bool isReused)
    {
        _world.Running = Told(start: false, program: true);
        _world.WhenWaited = () =>
        {
            if (_world.Clock.Now == TimeSpan.FromSeconds(10)) _world.Running = isReused ? Compiler with { Program = "/bin/cat" } : null;
        };

        Assert.Null(End());

        Assert.DoesNotContain("put back", _world.Did);
    }

    // One that was killed leaves its socket. Another user's can't be deleted, and stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItsSocketFileIsDeleted(bool isRefused)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe is no file there.");
        var socket = Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + _note.Name);
        _world.Running = null;
        if (isRefused) Directory.CreateDirectory(socket);
        else File.WriteAllText(socket, "");
        try
        {
            Assert.Null(End());

            Assert.False(File.Exists(socket));
        }
        finally
        {
            if (isRefused) Directory.Delete(socket);
        }
    }

    // As on Windows.
    [Fact]
    public void WhereAPipeIsNoFileNoneIsDeleted()
    {
        _world.Running = null;

        Assert.Null(new LoadedCompilerEnder(_world, _world, _world, _world, _world, _world, _world, new NoPipeFile(), _world, _world.Clock).End(NotePath, _world.Waits));

        Assert.Equal(["delete"], _world.Did);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("files", () => new LoadedCompilerEnder(null!, _world, _world, _world, _world, _world, _world, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("deleter", () => new LoadedCompilerEnder(_world, null!, _world, _world, _world, _world, _world, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("restorer", () => new LoadedCompilerEnder(_world, _world, null!, _world, _world, _world, _world, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("processes", () => new LoadedCompilerEnder(_world, _world, _world, null!, _world, _world, _world, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("caller", () => new LoadedCompilerEnder(_world, _world, _world, _world, null!, _world, _world, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("exits", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, null!, _world, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("ender", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, _world, null!, new PipeFileLocator(), _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("pipes", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, _world, _world, null!, _world, _world.Clock));
        Assert.Throws<ArgumentNullException>("others", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, _world, _world, new PipeFileLocator(), null!, _world.Clock));
        Assert.Throws<ArgumentNullException>("clock", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, _world, _world, new PipeFileLocator(), _world, null!));
        Assert.Throws<ArgumentException>("notePath", () => Ender().End("", _world.Waits));
        Assert.Throws<ArgumentNullException>("waits", () => Ender().End(NotePath, null!));
    }

    public void Dispose() => File.Delete(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + _note.Name));

    private static RunningProcess Told(bool start, bool program) => new(Compiler.Id, start ? Started : null, program ? Compiler.Program : null);

    private string? End() => Ender().End(NotePath, _world.Waits);

    private LoadedCompilerEnder Ender() => new(_world, _world, _world, _world, _world, _world, _world, new PipeFileLocator(), _world, _world.Clock);

    private sealed class World : ILoadedCompilerNoteFileReader, ILoadedCompilerNoteFileDeleter, ILoadedCompilerNoteFileRestorer, IRunningProcessReader, ILoadedCompilerCaller, IProcessExitWaiter, IProcessEnder, IPipeFinder
    {
        public LoadedCompilerNoteFile? File { get; set; }
        public bool KeepsFile { get; set; }
        public RunningProcess? Running { get; set; } = Compiler;
        // One that nobody may end does so then.
        public TimeSpan EndsAt { get; set; } = TimeSpan.MaxValue;
        public bool IsPipeThere { get; set; }
        public LoadedCompilerAnswer? Answer { get; set; }
        public Action? WhenAsked { get; set; }
        public Action? WhenEnded { get; set; }
        public Action? WhenWaited { get; set; }
        public List<string> Did { get; } = [];
        public Time Clock { get; } = new();

        LoadedCompilerNoteFile? ILoadedCompilerNoteFileReader.Read(string path)
        {
            Assert.Equal(NotePath, path);
            return File;
        }

        public bool Delete(string path)
        {
            Assert.Equal(NotePath, path);
            Did.Add("delete");
            return !KeepsFile;
        }

        public void Restore(string path, LoadedCompilerNoteFile file)
        {
            Assert.Equal((NotePath, File), (path, file));
            Did.Add("put back");
        }

        RunningProcess? IRunningProcessReader.Read(int id) => Running;

        public bool IsThere(string name)
        {
            Assert.Equal(File!.Note!.Name, name);
            return IsPipeThere;
        }

        public LoadedCompilerAnswer? Call(LoadedCompilerNote compiler, LoadedCompilerRequest request, TimeSpan accepts, TimeSpan answers)
        {
            Clock.Now += accepts + answers;
            Did.Add($"ask {request.Kind}");
            WhenAsked?.Invoke();
            return Answer;
        }

        public bool Wait(RunningProcess process, TimeSpan limit)
        {
            Clock.Now += limit;
            Did.Add("wait");
            var ended = Running is null || Clock.Now >= EndsAt;
            WhenWaited?.Invoke();
            return ended;
        }

        public void Waits(RunningProcess process) => Did.Add($"tell {process.Id}");

        public void End(RunningProcess process)
        {
            Assert.Equal(Compiler, process);
            Did.Add("end");
            WhenEnded?.Invoke();
        }
    }

    private sealed class NoPipeFile : IPipeFileLocator
    {
        public string? Locate(string name) => null;
    }

    private sealed class Time : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }
}
