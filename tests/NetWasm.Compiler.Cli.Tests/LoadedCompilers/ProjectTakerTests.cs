// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Text.Json;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class ProjectTakerTests : IDisposable
{
    private static readonly LoadedCompilerNote Asked = new("0123456789abcdef0123456789abcdef", new(7, DateTime.UnixEpoch, "nwc"));
    private readonly string _folder = Directory.CreateTempSubdirectory("netwasm-taker-").FullName;
    private readonly FileLocker _locks = new(new FileLockFactory(), TimeProvider.System);
    private readonly World _world = new();

    private readonly RecordingConsole _console = new();

    private string Note => Path.Combine(_folder, "note");

    private string LockPath => Path.Combine(_folder, "nwc.lock");

    // Both found the file of the one that failed. The first one deletes it and writes its own.
    [Fact]
    public async Task TheSecondOneSeesThatItIsLate()
    {
        var first = Take();
        Assert.Null(_locks.Lock(LockPath, TimeSpan.Zero));
        var second = Task.Run(Take, TestContext.Current.CancellationToken);

        _world.IsTakenOver = true;
        first.Dispose();

        Assert.Contains(ProjectTaker.TakenOver, (await Assert.ThrowsAsync<CompilerException>(() => second)).Message, StringComparison.Ordinal);
        AssertFree();
    }

    // It never had this one's request, so it may have ended for a reason of its own, or serve another nwc.
    [Theory]
    [InlineData(null, false)]
    [InlineData("0123456789abcdef0123456789abcdef", false)]
    [InlineData("00000000000000000000000000000000", true)]
    public void OneWhoseRequestWasNotTakenLooksForAnother(string? name, bool hasAnother)
    {
        (_world.IsTakenOver, _world.Note) = (true, name is null ? null : Asked with { Name = name });

        void Take() => Taker(_locks).Take(Asked, tookRequest: false, Note).Dispose();

        if (hasAnother) Assert.Contains(ProjectTaker.TakenOver, Assert.Throws<CompilerException>(Take).Message, StringComparison.Ordinal);
        else Take();
        Assert.False(_world.IsAsked);
        AssertFree();
    }

    // It takes one request at a time, so mostly the other build has no word from it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyOneOfTwoBuildsCompilesAfterAFailure(bool takesOne)
    {
        var builds = new Builds(_folder, _locks) { TakesOne = takesOne };

        var results = await Task.WhenAll(Task.Run(builds.Run, TestContext.Current.CancellationToken), Task.Run(builds.Run, TestContext.Current.CancellationToken));

        Assert.Equal([null, ProjectTaker.TakenOver], results.Order());
        Assert.Equal(1, builds.Compiled);
        AssertFree();
    }

    // It takes no lock, so it does not matter that this one is another user's.
    [Fact]
    public void ABuildWithoutALoadedCompilerNeedsNoLock()
    {
        var builds = new Builds(_folder, _world) { FindsOne = false };
        _world.LockFails = new UnauthorizedAccessException();

        Assert.Null(builds.Run());

        Assert.Equal(1, builds.Compiled);
    }

    [Fact]
    public void WhereTheLookFailsTheLockIsFree()
    {
        _world.Fails = new InvalidOperationException();

        Assert.Throws<InvalidOperationException>(Take);

        AssertFree();
    }

    // Another has it for longer, or its folder is gone, or it is another user's, which another build alone doesn't change.
    [Theory]
    [InlineData(null, "can't be locked, so another build may be writing this project's files; build again")]
    [InlineData(typeof(DirectoryNotFoundException), "can't be locked, so another build may be writing this project's files; build again")]
    [InlineData(typeof(UnauthorizedAccessException), "can't be opened. It may belong to another user, as after a build with sudo. " +
        "If no other build of this project runs, delete it, and build again")]
    public void WithoutTheLockNothingIsTaken(Type? fails, string says)
    {
        _world.LockFails = fails is null ? null : (Exception)Activator.CreateInstance(fails)!;

        foreach (var asked in new[] { Asked, null })
        {
            var error = Assert.Throws<CompilerException>(() => Taker(_world).Take(asked, tookRequest: asked is not null, Note));

            Assert.Contains($"{LockPath} {says}", error.Message, StringComparison.Ordinal);
        }
        Assert.False(_world.IsAsked);
    }

    // It compiles, which takes long for a large application.
    [Fact]
    public void ALongWaitIsToldOnce()
    {
        Assert.Throws<CompilerException>(() => Taker(_world).Take(null, tookRequest: false, Note));

        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(58)], _world.Limits);
        Assert.Equal(["NetWasm: Waiting for another compile of this project to end..."], _console.Lines);
    }

    // Two frameworks or configurations of a project build at once, each with a loaded compiler of its own.
    [Fact]
    public void EachOutputFolderHasItsOwnLock()
    {
        var other = Directory.CreateDirectory(Path.Combine(_folder, "other")).FullName;
        using var one = Taker(_locks).Take(null, tookRequest: false, Note);

        Taker(_locks).Take(null, tookRequest: false, Path.Combine(other, "note")).Dispose();

        Assert.Empty(_console.Lines);
        Assert.Null(_locks.Lock(LockPath, TimeSpan.Zero));
    }

    // The build ended it itself, and whoever compiled meanwhile may have left another one.
    [Fact]
    public void ABuildThatEndedOneLooksForNoFile()
    {
        (_world.IsTakenOver, _world.Note) = (true, Asked);

        Taker(_locks).Take(null, tookRequest: false, Note).Dispose();

        Assert.False(_world.IsAsked);
        Assert.Empty(_console.Lines);
        AssertFree();
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("locks", () => new ProjectTaker(null!, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("takeovers", () => new ProjectTaker(_locks, null!, _world, _console));
        Assert.Throws<ArgumentNullException>("notes", () => new ProjectTaker(_locks, _world, null!, _console));
        Assert.Throws<ArgumentNullException>("console", () => new ProjectTaker(_locks, _world, _world, null!));
        Assert.Throws<ArgumentException>("notePath", () => Taker(_locks).Take(Asked, tookRequest: true, ""));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private IDisposable Take() => Taker(_locks).Take(Asked, tookRequest: true, Note);

    private ProjectTaker Taker(IFileLocker locks) => new(locks, _world, _world, _console);

    private void AssertFree()
    {
        using var taken = _locks.Lock(LockPath, TimeSpan.Zero);
        Assert.NotNull(taken);
    }

    // Builds of one project that both asked the same loaded compiler, with its real file and the real lock.
    private sealed class Builds : ICompilerCliCommand, ILoadedCompilerAsker, ILoadedCompilerEnder, ILoadedCompilerStarter, IProcessExitWaiter, IProcessEnder
    {
        private readonly string _folder, _note;
        private readonly AskingCompileCliCommand _command;
        private int _compiled, _asked, _compiling;

        public Builds(string folder, IFileLocker locks)
        {
            (_folder, _note) = (folder, Path.Combine(folder, "note"));
            Write(Asked);
            _command = new(this, this, this, this, new ProjectTaker(locks, new TakeoverChecker(this, this, new LoadedCompilerNoteFileReader(FileAttempts.OfThisSystem), new EndReasonWriter()), RunningProcesses.Notes, new RecordingConsole()), new RecordingConsole());
        }

        public bool FindsOne { get; init; } = true;
        public bool TakesOne { get; init; }

        public int Compiled => _compiled;

        public string Name => "";

        public FrozenSet<string> Options => CompileCliOptions.Names;

        // Null, or the part of the error that tells why not.
        public string? Run()
        {
            try
            {
                Assert.Equal(0, _command.Run(NwcTestArguments.Read(CompileCliOptions.Names,
                    ["App.dll", "-out:app.wasm", $"-loadedcompiler:{_note}", "-loadedcompilerserver:server"])));
                return null;
            }
            catch (CompilerException exception)
            {
                return exception.Diagnostic.Message;
            }
        }

        public int Run(NwcArguments arguments)
        {
            Interlocked.Increment(ref _compiled);
            Assert.Equal(1, Interlocked.Increment(ref _compiling));
            Thread.Sleep(200);
            Interlocked.Decrement(ref _compiling);
            return 0;
        }

        public LoadedCompilerReply Ask(NwcArguments arguments, string notePath)
        {
            if (!FindsOne) return new(null, null);
            var number = Interlocked.Increment(ref _asked);
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref _asked) == 2, TimeSpan.FromMinutes(1)));
            return new(number == 1 || !TakesOne ? new(LoadedCompilerAnswerKind.Accepted) : null, Asked);
        }

        public string? End(string notePath, Action<RunningProcess> waits)
        {
            File.Delete(notePath);
            return null;
        }

        public void Start(NwcArguments arguments, string notePath, string serverPath) => Write(Asked with { Name = Guid.NewGuid().ToString("N") });

        public bool Wait(RunningProcess process, TimeSpan limit) => true;

        public void End(RunningProcess process) => throw new NotSupportedException();

        private void Write(LoadedCompilerNote note) => File.WriteAllBytes(_note, JsonSerializer.SerializeToUtf8Bytes(note, LoadedCompilerJsonContext.Default.LoadedCompilerNote));
    }

    private sealed class World : ITakeoverChecker, ILoadedCompilerNoteReader, IFileLocker
    {
        public bool IsTakenOver { get; set; }
        public LoadedCompilerNote? Note { get; set; }
        public bool IsAsked { get; private set; }
        public Exception? Fails { get; set; }
        public Exception? LockFails { get; set; }

        bool ITakeoverChecker.IsTakenOver(LoadedCompilerNote asked, string notePath)
        {
            Assert.Equal((Asked, "note"), (asked, Path.GetFileName(notePath)));
            IsAsked = true;
            return Fails is null ? IsTakenOver : throw Fails;
        }

        public LoadedCompilerNote? Read(string path)
        {
            Assert.Equal("note", Path.GetFileName(path));
            return Note;
        }

        public List<TimeSpan> Limits { get; } = [];

        public IFileLock? Lock(string path, TimeSpan limit)
        {
            Limits.Add(limit);
            return LockFails is null ? null : throw LockFails;
        }
    }
}
