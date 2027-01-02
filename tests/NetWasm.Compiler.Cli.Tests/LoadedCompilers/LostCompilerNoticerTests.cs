// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LostCompilerNoticerTests
{
    private static readonly LoadedCompilerNote Loaded = new("0123456789abcdef0123456789abcdef", new(7, DateTime.UnixEpoch, "nwc"));
    private readonly World _world = new();

    // Killed before it is asked, or while it compiles.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneThatIsGoneAndHasItsFileWasLost(bool whileAsked)
    {
        if (whileAsked) _world.WhenAsked = () => _world.Running = null;
        else _world.Running = null;

        Assert.Same(_world.Reply, Ask());

        Assert.Equal([LostCompilerNoticer.Reason], _world.Reasons);
    }

    // Its number is another program's now.
    [Fact]
    public void AnotherProgramIsNotTheLostOne()
    {
        _world.Running = new(7, DateTime.UnixEpoch.AddHours(1), "cat");

        Ask();

        Assert.Equal([LostCompilerNoticer.Reason], _world.Reasons);
    }

    // It runs, perhaps with other rights; it ended as one does; or both ended with dotnet watch, whose next one builds now.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void NothingIsToldOfAnyOther(bool runs, bool hasFile, bool serverRuns)
    {
        _world.Running = runs ? new(7, null, null) : null;
        _world.Note = hasFile ? Loaded : null;
        _world.ServerRuns = serverRuns;

        Assert.Same(_world.Reply, Ask());

        Assert.Empty(_world.Reasons);
    }

    // It is ended for that, and may only have had too much to do. One that a compile with diagnostics leaves alone was not asked.
    [Theory]
    [InlineData("-loadpatch+", null, true)]
    [InlineData("-loadpatch+", LoadedCompilerAnswerKind.NotServed, false)]
    [InlineData("-diagnosticlog:log", null, false)]
    public void OneThatDoesNotAnswerIsNoticed(string option, object? answer, bool isNoticed)
    {
        _world.Reply = new(answer is LoadedCompilerAnswerKind kind ? new(kind) : null, Loaded);

        Ask(option);

        Assert.Equal(isNoticed ? [EndReason.NoAnswer] : [], _world.Reasons);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("asker", () => new LostCompilerNoticer(null!, _world, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("notes", () => new LostCompilerNoticer(_world, null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("processes", () => new LostCompilerNoticer(_world, _world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("servers", () => new LostCompilerNoticer(_world, _world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("reasons", () => new LostCompilerNoticer(_world, _world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>("arguments", () => new LostCompilerNoticer(_world, _world, _world, _world, _world).Ask(null!, "note"));
    }

    private LoadedCompilerReply Ask(params string[] more) => new LostCompilerNoticer(_world, _world, _world, _world, _world)
        .Ask(NwcTestArguments.Read(CompileCliOptions.Names, ["App.dll", "-out:app.wasm", "-loadedcompiler:note", "-loadedcompilerserver:server", .. more]), "note");

    private sealed class World : ILoadedCompilerAsker, ILoadedCompilerNoteReader, IRunningProcessReader, IDevelopmentServerFinder, IEndReasonWriter
    {
        public LoadedCompilerReply Reply { get; set; } = new(null, null);
        public Action? WhenAsked { get; set; }
        public LoadedCompilerNote? Note { get; set; } = Loaded;
        public RunningProcess? Running { get; set; } = Loaded.Process;
        public bool ServerRuns { get; set; } = true;
        public List<string> Reasons { get; } = [];

        public LoadedCompilerReply Ask(NwcArguments arguments, string notePath)
        {
            Assert.Equal("note", notePath);
            WhenAsked?.Invoke();
            return Reply;
        }

        LoadedCompilerNote? ILoadedCompilerNoteReader.Read(string path) => Note;

        RunningProcess? IRunningProcessReader.Read(int id) => Running;

        public bool Runs(string serverPath)
        {
            Assert.Equal("server", serverPath);
            return ServerRuns;
        }

        public void Write(string notePath, string reason)
        {
            Assert.Equal("note", notePath);
            Reasons.Add(reason);
        }
    }
}
