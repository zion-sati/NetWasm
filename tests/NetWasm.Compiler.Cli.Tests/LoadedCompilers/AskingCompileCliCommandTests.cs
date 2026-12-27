// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class AskingCompileCliCommandTests
{
    private static readonly string[] Served = ["App.dll", "-out:app.wasm", "-loadedcompiler:note", "-loadedcompilerserver:server"];
    private static readonly LoadedCompilerNote Loaded = new("0123456789abcdef0123456789abcdef", new(7, default, "nwc"));
    private readonly World _world = new();
    private readonly RecordingConsole _console = new();

    [Fact]
    public void ABuildThatNamesNoneCompiles()
    {
        _world.Note = Loaded;

        Assert.Equal(0, Run("App.dll", "-out:app.wasm"));

        Assert.Equal(["compile"], _world.Did);
    }

    [Fact]
    public void ShowsWhatTheLoadedCompilerSaid()
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.Compiled) { Lines = ["one", "two"] };

        Assert.Equal(0, Run(Served));

        Assert.Equal(["ask whole"], _world.Did);
        Assert.Equal(["one", "two"], _console.Lines);
    }

    [Theory]
    [InlineData("-loadpatch+", "ask patch")]
    [InlineData("-loadpatch-", "ask whole")]
    public void SaysWhetherTheLastModuleMayStay(string option, string asked)
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.Compiled);

        Run([.. Served, option]);

        Assert.Equal([asked], _world.Did);
        Assert.Equal(new LoadedCompilerVersions("compiler", "command line", "environment"), _world.Asked!.Versions);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0123456789abcdef0123456789abcdef")]
    public void NamesTheFolderOfAnEdit(string? edit)
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.Compiled);

        Run([.. Served, "-loadpatch+", "-editfolder:edits", .. edit is null ? [] : new[] { $"-edit:{edit}" }]);

        Assert.Equal(edit, _world.Asked!.Edit);
    }

    [Fact]
    public void AnEditItDoesNotServeIsCompiledHere()
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.NotServed);
        _world.ExitCode = 3;

        Assert.Equal(3, Run(Served));

        Assert.Equal(["ask whole", "compile"], _world.Did);
    }

    // It is of another version, stuck or gone.
    [Theory]
    [InlineData(null)]
    [InlineData((int)LoadedCompilerAnswerKind.Ending)]
    [InlineData((int)LoadedCompilerAnswerKind.Accepted)]
    public void OneThatDoesNotAnswerIsReplaced(int? answer)
    {
        _world.Note = Loaded;
        _world.Answer = answer is { } kind ? new((LoadedCompilerAnswerKind)kind) : null;

        Assert.Equal(0, Run(Served));

        Assert.Equal(["ask whole", "end note", "compile", "start note server"], _world.Did);
    }

    // The file of one that is gone is deleted too.
    [Fact]
    public void WhereNoneRunsOneIsStarted()
    {
        Assert.Equal(0, Run(Served));

        Assert.Equal(["end note", "compile", "start note server"], _world.Did);
    }

    // They would be written beside the guard over the project's files, and for an edit that is not served too.
    [Theory]
    [InlineData("-diagnostictrace:obj/trace")]
    [InlineData("-diagnosticlog:obj/log")]
    public void ACompileThatWritesDiagnosticsHasNone(string option)
    {
        _world.Note = Loaded;

        Assert.Equal(0, Run([.. Served, option]));

        Assert.Equal(["end note", "compile"], _world.Did);
    }

    [Fact]
    public void AFailedCompileStartsNone()
    {
        _world.ExitCode = 1;

        Assert.Equal(1, Run(Served));

        Assert.Equal(["end note", "compile"], _world.Did);
    }

    // Two compilers would write the same files.
    [Fact]
    public void NothingIsCompiledBesideOneThatStays()
    {
        _world.Note = Loaded;
        _world.Stuck = Loaded.Process;

        var error = Assert.Throws<CompilerException>(() => Run(Served));

        Assert.Contains("process 7", error.Message, StringComparison.Ordinal);
        Assert.Equal(["ask whole", "end note"], _world.Did);
    }

    [Fact]
    public void NeedsTheServersFile()
    {
        var error = Assert.ThrowsAny<Exception>(() => Run("App.dll", "-out:app.wasm", "-loadedcompiler:note"));

        Assert.Contains("-loadedcompiler needs -loadedcompilerserver", error.Message, StringComparison.Ordinal);
        Assert.Empty(_world.Did);
    }

    [Fact]
    public void IsTheCompileCommand()
    {
        Assert.Equal(("", CompileCliOptions.Names), (Command().Name, Command().Options));
        Assert.Throws<ArgumentNullException>("arguments", () => Command().Run(null!));
        Assert.Throws<ArgumentNullException>("compile", () => new AskingCompileCliCommand(null!, _world, _world, _world, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("running", () => new AskingCompileCliCommand(_world, null!, _world, _world, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("versions", () => new AskingCompileCliCommand(_world, _world, null!, _world, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("caller", () => new AskingCompileCliCommand(_world, _world, _world, null!, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("ender", () => new AskingCompileCliCommand(_world, _world, _world, _world, null!, _world, _console));
        Assert.Throws<ArgumentNullException>("starter", () => new AskingCompileCliCommand(_world, _world, _world, _world, _world, null!, _console));
        Assert.Throws<ArgumentNullException>("console", () => new AskingCompileCliCommand(_world, _world, _world, _world, _world, _world, null!));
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
        processes.Running = Loaded.Process;
        Assert.Same(Loaded, reader.Read("note"));
        Assert.Throws<ArgumentNullException>("notes", () => new RunningLoadedCompilerReader(null!, processes));
        Assert.Throws<ArgumentNullException>("processes", () => new RunningLoadedCompilerReader(_world, null!));
    }

    private int Run(params string[] arguments) => Command().Run(NwcTestArguments.Read(CompileCliOptions.Names, arguments));

    private AskingCompileCliCommand Command() => new(_world, _world, _world, _world, _world, _world, _console);

    private sealed class Processes : IRunningProcessReader
    {
        public RunningProcess? Running { get; set; }

        public RunningProcess? Read(int id) => Running;
    }

    private sealed class World : ICompilerCliCommand, ILoadedCompilerNoteReader, ILoadedCompilerVersionReader, ILoadedCompilerCaller,
        ILoadedCompilerEnder, ILoadedCompilerStarter
    {
        public LoadedCompilerNote? Note { get; set; }
        public LoadedCompilerAnswer? Answer { get; set; }
        public LoadedCompilerRequest? Asked { get; private set; }
        public RunningProcess? Stuck { get; set; }
        public int ExitCode { get; set; }
        public List<string> Did { get; } = [];

        public string Name => "";

        public FrozenSet<string> Options => CompileCliOptions.Names;

        public int Run(NwcArguments arguments)
        {
            Did.Add("compile");
            return ExitCode;
        }

        public LoadedCompilerNote? Read(string path)
        {
            Assert.Equal("note", path);
            return Note;
        }

        public LoadedCompilerVersions Read(NwcArguments arguments) => new("compiler", "command line", "environment");

        public LoadedCompilerAnswer? Call(LoadedCompilerNote compiler, LoadedCompilerRequest request, TimeSpan accepts, TimeSpan answers)
        {
            Assert.Same(Note, compiler);
            Assert.Equal((LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile), (request.Protocol, request.Kind));
            Asked = request;
            Did.Add(request.WholeModule ? "ask whole" : "ask patch");
            return Answer;
        }

        public RunningProcess? End(string notePath)
        {
            Did.Add($"end {notePath}");
            return Stuck;
        }

        public void Start(NwcArguments arguments, string notePath, string serverPath) => Did.Add($"start {notePath} {serverPath}");
    }
}
