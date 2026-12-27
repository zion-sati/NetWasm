// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class LoadedCompilerEnderTests : IDisposable
{
    private static readonly RunningProcess Compiler = new(7, new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc), "/tools/nwc");
    private readonly string _path = Path.GetTempFileName();
    private readonly LoadedCompilerNote _note = new(Guid.NewGuid().ToString("N"), Compiler);
    private readonly World _world = new();

    public LoadedCompilerEnderTests() => _world.Note = _note;

    [Fact]
    public void OneThatIsAskedEndsByItself()
    {
        _world.WhenAsked = () => _world.Running = null;
        _world.Answer = new(LoadedCompilerAnswerKind.Ending);

        Assert.Null(Ender().End(_path));

        Assert.Equal(["ask End", "wait"], _world.Did);
        Assert.False(File.Exists(_path));
    }

    // It is in the middle of something, or stuck.
    [Theory]
    [InlineData(null)]
    [InlineData((int)LoadedCompilerAnswerKind.NotServed)]
    public void OneThatDoesNotSayItEndsIsEnded(int? answer)
    {
        _world.Answer = answer is { } kind ? new((LoadedCompilerAnswerKind)kind) : null;
        _world.WhenEnded = () => _world.Running = null;

        Assert.Null(Ender().End(_path));

        Assert.Equal(["ask End", "end", "wait"], _world.Did);
    }

    [Fact]
    public void OneThatSaysItEndsAndDoesNotIsEnded()
    {
        _world.Answer = new(LoadedCompilerAnswerKind.Ending);
        _world.WhenEnded = () => _world.Running = null;

        Assert.Null(Ender().End(_path));

        Assert.Equal(["ask End", "wait", "end", "wait"], _world.Did);
    }

    // Then no build may write the project's files.
    [Fact]
    public void OneThatStaysIsNamed()
    {
        _world.Answer = new(LoadedCompilerAnswerKind.Ending);

        Assert.Equal(Compiler, Ender().End(_path));

        Assert.True(File.Exists(_path));
        // Though it used up each of the times.
        Assert.Equal(TimeSpan.FromSeconds(15), _world.Clock.Now);
    }

    // The machine was started again since, or the process ended: whoever has the number now is somebody else's.
    [Theory]
    [InlineData(false, 0, null)]
    [InlineData(true, 1, null)]
    [InlineData(true, 0, "/bin/cat")]
    public void AnotherProcessIsLeftAlone(bool runs, int minutes, string? program)
    {
        _world.Running = runs ? Compiler with { Started = Compiler.Started.AddMinutes(minutes), Program = program ?? Compiler.Program } : null;

        Assert.Null(Ender().End(_path));

        Assert.Equal(runs ? [] : ["wait"], _world.Did);
        Assert.False(File.Exists(_path));
    }

    // It cannot be read any more, and still has the project's files open.
    [Fact]
    public void OneThatIsEndingIsWaitedFor()
    {
        _world.Running = null;
        _world.IsEnding = true;

        Assert.Equal(Compiler, Ender().End(_path));

        Assert.Equal(["wait"], _world.Did);
        Assert.Equal(TimeSpan.FromSeconds(5), _world.Clock.Now);
        Assert.True(File.Exists(_path));
    }

    [Fact]
    public void AFileThatNamesNoneStays()
    {
        _world.Note = null;

        Assert.Null(Ender().End(_path));

        Assert.Empty(_world.Did);
        Assert.True(File.Exists(_path));
    }

    // One that was killed leaves its socket.
    [Fact]
    public void ItsSocketFileIsDeleted()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A pipe is no file there.");
        var socket = Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + _note.Name);
        File.WriteAllText(socket, "");
        _world.Running = null;

        Ender().End(_path);

        Assert.False(File.Exists(socket));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("notes", () => new LoadedCompilerEnder(null!, _world, _world, _world, _world, new PipeFileLocator(), _world.Clock));
        Assert.Throws<ArgumentNullException>("processes", () => new LoadedCompilerEnder(_world, null!, _world, _world, _world, new PipeFileLocator(), _world.Clock));
        Assert.Throws<ArgumentNullException>("caller", () => new LoadedCompilerEnder(_world, _world, null!, _world, _world, new PipeFileLocator(), _world.Clock));
        Assert.Throws<ArgumentNullException>("exits", () => new LoadedCompilerEnder(_world, _world, _world, null!, _world, new PipeFileLocator(), _world.Clock));
        Assert.Throws<ArgumentNullException>("ender", () => new LoadedCompilerEnder(_world, _world, _world, _world, null!, new PipeFileLocator(), _world.Clock));
        Assert.Throws<ArgumentNullException>("pipes", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, null!, _world.Clock));
        Assert.Throws<ArgumentNullException>("clock", () => new LoadedCompilerEnder(_world, _world, _world, _world, _world, new PipeFileLocator(), null!));
        Assert.Throws<ArgumentException>("notePath", () => Ender().End(""));
    }

    public void Dispose() => File.Delete(_path);

    private LoadedCompilerEnder Ender() => new(_world, _world, _world, _world, _world, new PipeFileLocator(), _world.Clock);

    private sealed class World : ILoadedCompilerNoteReader, IRunningProcessReader, ILoadedCompilerCaller, IProcessExitWaiter, IProcessEnder
    {
        public LoadedCompilerNote? Note { get; set; }
        public RunningProcess? Running { get; set; } = Compiler;
        public bool IsEnding { get; set; }
        public LoadedCompilerAnswer? Answer { get; set; }
        public Action? WhenAsked { get; set; }
        public Action? WhenEnded { get; set; }
        public List<string> Did { get; } = [];
        public Time Clock { get; } = new();

        LoadedCompilerNote? ILoadedCompilerNoteReader.Read(string path) => Note;

        RunningProcess? IRunningProcessReader.Read(int id) => Running;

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
            return Running is null && !IsEnding;
        }

        public void End(RunningProcess process)
        {
            Assert.Equal(Compiler, process);
            Did.Add("end");
            WhenEnded?.Invoke();
        }
    }

    private sealed class Time : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }
}
