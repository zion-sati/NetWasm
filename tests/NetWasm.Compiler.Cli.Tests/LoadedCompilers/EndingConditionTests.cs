// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class EndingConditionTests : IDisposable
{
    private const string Name = "0123456789abcdef0123456789abcdef";
    private const long Gigabyte = 1024L * 1024 * 1024;
    private readonly string _path = Path.GetTempFileName();
    private readonly ManualClock _clock = new();
    private readonly World _world = new();

    [Fact]
    public void HoldsWhereTheProjectsFileNamesAnother()
    {
        var condition = new NoteGoneCondition("note", Name, _world);
        Assert.True(condition.Holds());

        _world.Note = new(Name, new(1, default, "nwc"));
        Assert.False(condition.Holds());
        new ProjectFilesGuard(condition).Check();

        _world.Note = _world.Note with { Name = "ffffffffffffffffffffffffffffffff" };
        Assert.True(condition.Holds());
        Assert.Throws<LoadedCompilerReplacedException>(new ProjectFilesGuard(condition).Check);
    }

    // Whoever deleted the lock's file has the project now, so nobody is told a reason.
    [Fact]
    public void HoldsOnceTheLocksFileIsAnothers()
    {
        var taken = new TakenLock();
        var condition = new LockLostCondition(taken);
        Assert.False(condition.Holds());
        new LockGuardFactory().Create(taken).Check();

        taken.Lost = true;

        Assert.True(condition.Holds());
        Assert.Null(condition.Reason);
        Assert.Throws<LoadedCompilerReplacedException>(new LockGuardFactory().Create(taken).Check);
        Assert.Throws<ArgumentNullException>("taken", () => new LockLostCondition(null!));
    }

    private sealed class TakenLock : IFileLock
    {
        public bool Lost { get; set; }
        public bool Holds() => !Lost;
        public void Dispose() { }
    }

    [Fact]
    public void KnowsWhetherItIsStillInTheProject()
    {
        Assert.True(new ProjectFolderChecker(static () => "/project").Check("/project"));
        Assert.False(new ProjectFolderChecker(static () => "/project2").Check("/project"));
        Assert.False(new ProjectFolderChecker(static () => throw new DirectoryNotFoundException()).Check("/project"));
        Assert.Throws<ArgumentNullException>("current", () => new ProjectFolderChecker(null!));
        Assert.Throws<ArgumentException>("folder", () => new ProjectFolderChecker(static () => "").Check(""));

        var root = Directory.CreateTempSubdirectory("netwasm-project-").FullName;
        var (project, moved) = (Path.Combine(root, "App"), Path.Combine(root, "App.bak"));
        Directory.CreateDirectory(project);
        Assert.True(new ProjectPathChecker().Check(project));
        Directory.Move(project, moved);
        Assert.False(new ProjectPathChecker().Check(project));
        Directory.Move(moved, project);
        Assert.True(new ProjectPathChecker().Check(project));
        Directory.Delete(root, recursive: true);
        Assert.False(new ProjectPathChecker().Check(project));
        Assert.Throws<ArgumentException>("folder", () => new ProjectPathChecker().Check(""));
    }

    // A build with other rights takes the file away and may put it back. The loaded compiler looks for its name, not for whose the file
    // is. One that did not look meanwhile goes on.
    [Fact]
    public void AFileThatComesBackIsItsFile()
    {
        File.WriteAllText(_path, $$$"""{"Name":"{{{Name}}}","Process":{"Id":7,"Started":"2026-12-27T00:00:00Z","Program":"nwc"}}""");
        var condition = new NoteGoneCondition(_path, Name, RunningProcesses.Notes);
        var guard = new ProjectFilesGuard(condition);
        var file = new LoadedCompilerNoteFileReader(FileAttempts.OfThisSystem).Read(_path)!;
        guard.Check();

        Assert.True(new LoadedCompilerNoteFileDeleter(FileAttempts.OfThisSystem).Delete(_path));
        Assert.True(condition.Holds());
        Assert.Throws<LoadedCompilerReplacedException>(guard.Check);
        new LoadedCompilerNoteFileRestorer(FileAttempts.OfThisSystem).Restore(_path, file);

        Assert.False(condition.Holds());
        guard.Check();
    }

    // The first build comes before the server.
    [Fact]
    public void WaitsTwoMinutesForTheServerToStart()
    {
        _world.Runs = false;
        var condition = Server();

        _clock.Now = TimeSpan.FromSeconds(119);
        Assert.False(condition.Holds());
        _clock.Now = TimeSpan.FromSeconds(120);
        Assert.True(condition.Holds());
    }

    [Fact]
    public void EndsHalfAMinuteAfterTheServer()
    {
        var condition = Server();
        _clock.Now = TimeSpan.FromMinutes(10);
        Assert.False(condition.Holds());

        _world.Runs = false;
        _clock.Now += TimeSpan.FromSeconds(29);
        Assert.False(condition.Holds());
        _clock.Now += TimeSpan.FromSeconds(1);
        Assert.True(condition.Holds());

        // Another took its place meanwhile.
        _world.Runs = true;
        Assert.False(condition.Holds());
    }

    [Fact]
    public void EndsWithoutEdits()
    {
        var condition = new IdleCondition(TimeSpan.FromMinutes(1), _clock);

        _clock.Now = TimeSpan.FromSeconds(59);
        Assert.False(condition.Holds());
        _clock.Now = TimeSpan.FromSeconds(60);
        Assert.True(condition.Holds());
    }

    [Theory]
    [InlineData(64, 7, false)]
    [InlineData(64, 6, true)]
    [InlineData(8, 1, false)]
    [InlineData(8, 0, true)]
    public void EndsWhereMemoryRunsShort(int total, int free, bool holds)
    {
        _world.Memory = new(total * Gigabyte, free * Gigabyte);

        Assert.Equal(holds, new MemoryShortCondition(_world).Holds());
    }

    [Theory]
    // No limit, or one that the machine's load is below.
    [InlineData(64, 40, 2, 58, 24)]
    [InlineData(64, 64, 2, 58, 0)]
    // A limit below the load: what the heap leaves of it, while the machine has that much.
    [InlineData(24, 46, 2, 82, 22)]
    [InlineData(24, 70, 2, 82, 12)]
    [InlineData(24, 90, 2, 82, -8)]
    public void ALimitOfTheHeapIsNotTheMachines(int available, int load, int heap, int highLoad, int free) =>
        Assert.Equal(new MachineMemory(available * Gigabyte, free * Gigabyte),
            MachineMemory.Of(available * Gigabyte, load * Gigabyte, heap * Gigabyte, highLoad * Gigabyte));

    [Fact]
    public void ReadsTheMachinesMemory()
    {
        var memory = new MachineMemoryReader().Read();

        Assert.InRange(memory.Total, Gigabyte / 4, long.MaxValue);
        Assert.InRange(memory.Free, 1, memory.Total);
    }

    [Fact]
    public void EachAnswerStartsTheTimesAnew()
    {
        _world.Note = new(Name, new(1, default, "nwc"));
        _world.Memory = new(64 * Gigabyte, 64 * Gigabyte);
        var conditions = new EndingConditionFactory(_world, _world, _world, _world, _clock).Create(new(Name, "note", _path, new("nwc", [], "", "/project"), []));

        Assert.DoesNotContain(conditions, static condition => condition.Holds());
        _clock.Now = TimeSpan.FromMinutes(15);
        Assert.Contains(conditions, static condition => condition is IdleCondition && condition.Holds());
        _world.Folder = "/project2";
        Assert.Contains(conditions, static condition => condition is ProjectMovedCondition && condition.Holds());
        // Of the others the user knows, or there is nobody to tell.
        Assert.Equal(["it had no edit for 15 minutes", "the machine ran short of free memory"], conditions.Select(static condition => condition.Reason).OfType<string>());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("notePath", () => new NoteGoneCondition(null!, Name, _world));
        Assert.Throws<ArgumentNullException>("name", () => new NoteGoneCondition("note", null!, _world));
        Assert.Throws<ArgumentNullException>("notes", () => new NoteGoneCondition("note", Name, null!));
        Assert.Throws<ArgumentNullException>("serverPath", () => new ServerGoneCondition(null!, _world, _clock));
        Assert.Throws<ArgumentNullException>("servers", () => new ServerGoneCondition(_path, null!, _clock));
        Assert.Throws<ArgumentNullException>("clock", () => new ServerGoneCondition(_path, _world, null!));
        Assert.Throws<ArgumentNullException>("clock", () => new IdleCondition(default, null!));
        Assert.Throws<ArgumentNullException>("memory", () => new MemoryShortCondition(null!));
        Assert.Throws<ArgumentNullException>("gone", () => new ProjectFilesGuard(null!));
        Assert.Throws<ArgumentNullException>("folder", () => new ProjectMovedCondition(null!, _world));
        Assert.Throws<ArgumentNullException>("folders", () => new ProjectMovedCondition("/project", null!));
        Assert.Throws<ArgumentNullException>("folders", () => new EndingConditionFactory(null!, _world, _world, _world, _clock));
        Assert.Throws<ArgumentNullException>("notes", () => new EndingConditionFactory(_world, null!, _world, _world, _clock));
        Assert.Throws<ArgumentNullException>("servers", () => new EndingConditionFactory(_world, _world, null!, _world, _clock));
        Assert.Throws<ArgumentNullException>("memory", () => new EndingConditionFactory(_world, _world, _world, null!, _clock));
        Assert.Throws<ArgumentNullException>("clock", () => new EndingConditionFactory(_world, _world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("start", () => new EndingConditionFactory(_world, _world, _world, _world, _clock).Create(null!));
    }

    public void Dispose() => File.Delete(_path);

    private ServerGoneCondition Server() => new(_path, _world, _clock);

    private sealed class World : IProjectFolderChecker, ILoadedCompilerNoteReader, IDevelopmentServerFinder, IMachineMemoryReader
    {
        public LoadedCompilerNote? Note { get; set; }
        public bool Runs { get; set; } = true;
        public MachineMemory Memory { get; set; }
        public string Folder { get; set; } = "/project";

        public bool Check(string folder) => folder == Folder;

        LoadedCompilerNote? ILoadedCompilerNoteReader.Read(string path) => Note;

        bool IDevelopmentServerFinder.Runs(string serverPath) => Runs;

        MachineMemory IMachineMemoryReader.Read() => Memory;
    }
}
