// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LoadedCompilerAskerTests
{
    private static readonly string[] Served = ["App.dll", "-out:app.wasm", "-loadedcompiler:note", "-loadedcompilerserver:server"];
    private static readonly LoadedCompilerNote Loaded = new("0123456789abcdef0123456789abcdef", new(7, DateTime.UnixEpoch, "nwc"));
    private static readonly CompilerProgram Program = new("nwc", [], "", "");
    private readonly World _world = new();

    [Theory]
    [InlineData("-loadpatch+", false)]
    [InlineData("-loadpatch-", true)]
    public void SaysWhetherTheLastModuleMayStay(string option, bool wholeModule)
    {
        _world.Note = Loaded;

        Assert.Same(_world.Answer, Ask([.. Served, option]).Answer);

        Assert.Equal((LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile, wholeModule), (_world.Asked!.Protocol, _world.Asked.Kind, _world.Asked.WholeModule));
        Assert.Equal(new LoadedCompilerVersions("compiler", "command line", "environment"), _world.Asked.Versions);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0123456789abcdef0123456789abcdef")]
    public void NamesTheFolderOfAnEdit(string? edit)
    {
        _world.Note = Loaded;

        Ask([.. Served, "-loadpatch+", "-editfolder:edits", .. edit is null ? [] : new[] { $"-edit:{edit}" }]);

        Assert.Equal(edit, _world.Asked!.Edit);
    }

    // They would be written beside the guard over the project's files, and for an edit that is not served too. But it is known that one runs.
    [Theory]
    [InlineData("-diagnostictrace:obj/trace")]
    [InlineData("-diagnosticlog:obj/log")]
    public void ACompileThatWritesDiagnosticsAsksNone(string option)
    {
        _world.Note = Loaded;

        Assert.Equal(new(null, Loaded), Ask([.. Served, option]));

        Assert.Null(_world.Asked);
    }

    [Fact]
    public void WhereNoneRunsNobodyIsAsked()
    {
        Assert.Equal(new(null, null), Ask(Served));

        Assert.Null(_world.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneThatGivesNoAnswerFailedOrWasTakenOver(bool isTakenOver)
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.Accepted);
        _world.TakenOver = isTakenOver;

        var reply = Ask(Served);

        Assert.Equal((isTakenOver ? LoadedCompilerAnswerKind.Replaced : LoadedCompilerAnswerKind.Accepted, Loaded), (reply.Answer!.Kind, reply.Asked));
    }

    // It never took the request, so it may as well have ended by itself.
    [Fact]
    public void OneThatDoesNotListenIsNotReplaced()
    {
        _world.Note = Loaded;
        _world.Answer = null;
        _world.TakenOver = true;

        Assert.Equal(new(null, Loaded), Ask(Served));
    }

    // One that ended without a word, or whose number another process has now, is not asked.
    [Fact]
    public void OnlyOneThatRunsIsAsked()
    {
        var processes = new Processes();
        var reader = new RunningLoadedCompilerReader(_world, processes);
        Assert.Null(reader.Read("note"));
        _world.Note = Loaded;
        Assert.Null(reader.Read("note"));
        processes.Running = Loaded.Process with { Program = "other" };
        Assert.Null(reader.Read("note"));
        // Another user's would not take the connection.
        processes.Running = Loaded.Process with { Program = null };
        Assert.Null(reader.Read("note"));
        processes.Running = Loaded.Process;
        Assert.Same(Loaded, reader.Read("note"));
        Assert.Throws<ArgumentNullException>("notes", () => new RunningLoadedCompilerReader(null!, processes));
        Assert.Throws<ArgumentNullException>("processes", () => new RunningLoadedCompilerReader(_world, null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("arguments", () => new LoadedCompilerAsker(_world, Program, _world, _world, _world).Ask(null!, "note"));
        Assert.Throws<ArgumentNullException>("running", () => new LoadedCompilerAsker(null!, Program, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("program", () => new LoadedCompilerAsker(_world, null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>("versions", () => new LoadedCompilerAsker(_world, Program, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("caller", () => new LoadedCompilerAsker(_world, Program, _world, null!, _world));
        Assert.Throws<ArgumentNullException>("takeovers", () => new LoadedCompilerAsker(_world, Program, _world, _world, null!));
    }

    private LoadedCompilerReply Ask(params string[] arguments) =>
        new LoadedCompilerAsker(_world, Program, _world, _world, _world).Ask(NwcTestArguments.Read(CompileCliOptions.Names, arguments), "note");

    private sealed class Processes : IRunningProcessReader
    {
        public RunningProcess? Running { get; set; }

        public RunningProcess? Read(int id) => Running;
    }

    private sealed class World : ILoadedCompilerNoteReader, ILoadedCompilerVersionReader, ILoadedCompilerCaller, ITakeoverChecker
    {
        public LoadedCompilerNote? Note { get; set; }
        public bool TakenOver { get; set; }
        public LoadedCompilerAnswer? Answer { get; set; } = new(LoadedCompilerAnswerKind.Compiled);
        public LoadedCompilerRequest? Asked { get; private set; }

        public LoadedCompilerNote? Read(string path)
        {
            Assert.Equal("note", path);
            return Note;
        }

        public bool IsTakenOver(LoadedCompilerNote asked, string notePath)
        {
            Assert.Equal((Loaded, "note"), (asked, notePath));
            return TakenOver;
        }

        public LoadedCompilerVersions Read(CompilerProgram program, NwcArguments arguments) => new(program == Program ? "compiler" : "", "command line", "environment");

        public LoadedCompilerAnswer? Call(LoadedCompilerNote compiler, LoadedCompilerRequest request, TimeSpan accepts, TimeSpan answers)
        {
            Assert.Same(Note, compiler);
            // One that still writes the files of the edit before is not ended for it.
            Assert.Equal((TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30)), (accepts, answers));
            Asked = request;
            return Answer;
        }
    }
}
