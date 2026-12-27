// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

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

    // The first build comes before the server.
    [Fact]
    public void WaitsTwoMinutesForTheServerToStart()
    {
        var condition = Server();
        File.Delete(_path);

        _clock.Now = TimeSpan.FromSeconds(119);
        Assert.False(condition.Holds());
        _clock.Now = TimeSpan.FromSeconds(120);
        Assert.True(condition.Holds());
    }

    // A server that was killed leaves its file.
    [Theory]
    [InlineData("{\"token\":\"t\",\"port\":1,\"pid\":7,\"loadPatches\":true}", false)]
    [InlineData("{\"pid\":0}", true)]
    [InlineData("null", true)]
    [InlineData("{\"pid\":", true)]
    public void EndsHalfAMinuteAfterTheServer(string after, bool runs)
    {
        File.WriteAllText(_path, """{"token":"t","port":1,"pid":7,"loadPatches":true}""");
        var condition = Server();
        _clock.Now = TimeSpan.FromMinutes(10);
        Assert.False(condition.Holds());

        File.WriteAllText(_path, after);
        _world.Runs = runs;
        _clock.Now += TimeSpan.FromSeconds(29);
        Assert.False(condition.Holds());
        _clock.Now += TimeSpan.FromSeconds(1);
        Assert.True(condition.Holds());

        // Another took its place meanwhile.
        File.WriteAllText(_path, """{"pid":8}""");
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
        var conditions = new EndingConditionFactory(_world, _world, _world, _clock).Create(new(Name, "note", _path, []));

        Assert.DoesNotContain(conditions, static condition => condition.Holds());
        _clock.Now = TimeSpan.FromMinutes(15);
        Assert.Contains(conditions, static condition => condition is IdleCondition && condition.Holds());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("notePath", () => new NoteGoneCondition(null!, Name, _world));
        Assert.Throws<ArgumentNullException>("name", () => new NoteGoneCondition("note", null!, _world));
        Assert.Throws<ArgumentNullException>("notes", () => new NoteGoneCondition("note", Name, null!));
        Assert.Throws<ArgumentNullException>("serverPath", () => new ServerGoneCondition(null!, _world, _clock));
        Assert.Throws<ArgumentNullException>("processes", () => new ServerGoneCondition(_path, null!, _clock));
        Assert.Throws<ArgumentNullException>("clock", () => new ServerGoneCondition(_path, _world, null!));
        Assert.Throws<ArgumentNullException>("clock", () => new IdleCondition(default, null!));
        Assert.Throws<ArgumentNullException>("memory", () => new MemoryShortCondition(null!));
        Assert.Throws<ArgumentNullException>("gone", () => new ProjectFilesGuard(null!));
        Assert.Throws<ArgumentNullException>("notes", () => new EndingConditionFactory(null!, _world, _world, _clock));
        Assert.Throws<ArgumentNullException>("processes", () => new EndingConditionFactory(_world, null!, _world, _clock));
        Assert.Throws<ArgumentNullException>("memory", () => new EndingConditionFactory(_world, _world, null!, _clock));
        Assert.Throws<ArgumentNullException>("clock", () => new EndingConditionFactory(_world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("start", () => new EndingConditionFactory(_world, _world, _world, _clock).Create(null!));
    }

    public void Dispose() => File.Delete(_path);

    private ServerGoneCondition Server() => new(_path, _world, _clock);

    private sealed class World : ILoadedCompilerNoteReader, IRunningProcessReader, IMachineMemoryReader
    {
        public LoadedCompilerNote? Note { get; set; }
        public bool Runs { get; set; } = true;
        public MachineMemory Memory { get; set; }

        LoadedCompilerNote? ILoadedCompilerNoteReader.Read(string path) => Note;

        RunningProcess? IRunningProcessReader.Read(int id) => Runs ? new(id, default, "node") : null;

        MachineMemory IMachineMemoryReader.Read() => Memory;
    }
}
