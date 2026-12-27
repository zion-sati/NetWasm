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
    private static readonly CompilerProgram Program = new("/tools/nwc", [], "/tools", "/project");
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

        Assert.Equal(["ask"], _world.Did);
        Assert.Equal(["one", "two"], _console.Lines);
    }

    [Fact]
    public void AnEditItDoesNotServeIsCompiledHere()
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.NotServed);
        _world.ExitCode = 3;

        Assert.Equal(3, Run(Served));

        Assert.Equal(["ask", "compile"], _world.Did);
    }

    // It is of another version, stuck or gone.
    [Theory]
    [InlineData(null)]
    [InlineData((int)LoadedCompilerAnswerKind.Ending)]
    [InlineData((int)LoadedCompilerAnswerKind.Accepted)]
    [InlineData((int)LoadedCompilerAnswerKind.Dropped)]
    public void OneThatDoesNotAnswerIsReplaced(int? answer)
    {
        _world.Note = Loaded;
        _world.Answer = answer is { } kind ? new((LoadedCompilerAnswerKind)kind) : null;

        Assert.Equal(0, Run(Served));

        Assert.Equal(["ask", "end note", "compile", "start note server"], _world.Did);
    }

    // The file of one that is gone is deleted too.
    [Fact]
    public void WhereNoneRunsOneIsStarted()
    {
        Assert.Equal(0, Run(Served));

        Assert.Equal(["end note", "compile", "start note server"], _world.Did);
    }

    [Fact]
    public void ABuildSucceedsWhereNoneCanStart()
    {
        _world.StartFails = new NotSupportedException("no access list");
        var command = new AskingCompileCliCommand(_world, _world, _world, new OptionalLoadedCompilerStarter(_world, _console), _console);

        Assert.Equal(0, command.Run(NwcTestArguments.Read(CompileCliOptions.Names, Served)));

        Assert.Equal(["end note", "compile", "start note server"], _world.Did);
        Assert.Equal(["NetWasm: No compiler stays loaded for the next edit: no access list"], _console.Lines);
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

    // It writes the same files now.
    [Fact]
    public void NothingIsCompiledBesideTheBuildThatTookOver()
    {
        _world.Note = Loaded;
        _world.Answer = new(LoadedCompilerAnswerKind.Replaced);

        var error = Assert.ThrowsAny<Exception>(() => Run(Served));

        Assert.Contains("another build of this project took over, or its obj folder was cleaned; build again", error.Message, StringComparison.Ordinal);
        Assert.Equal(["ask"], _world.Did);
    }

    [Fact]
    public void ALongWaitForItsEndIsTold()
    {
        _world.TakesLong = true;

        Assert.Equal(0, Run(Served));

        Assert.Equal(["NetWasm: Waiting for process 7, which compiles this project for dotnet watch, to end..."], _console.Lines);
    }

    // Two compilers would write the same files.
    [Fact]
    public void NothingIsCompiledBesideOneThatStays()
    {
        _world.Note = Loaded;
        _world.Reason = "process 7 stays";

        var error = Assert.Throws<CompilerException>(() => Run(Served));

        Assert.Contains("process 7 stays", error.Message, StringComparison.Ordinal);
        Assert.Equal(["ask", "end note"], _world.Did);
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
        Assert.Throws<ArgumentNullException>("compile", () => new AskingCompileCliCommand(null!, _world, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("asker", () => new AskingCompileCliCommand(_world, null!, _world, _world, _console));
        Assert.Throws<ArgumentNullException>("ender", () => new AskingCompileCliCommand(_world, _world, null!, _world, _console));
        Assert.Throws<ArgumentNullException>("starter", () => new AskingCompileCliCommand(_world, _world, _world, null!, _console));
        Assert.Throws<ArgumentNullException>("console", () => new AskingCompileCliCommand(_world, _world, _world, _world, null!));
    }

    private int Run(params string[] arguments) => Command().Run(NwcTestArguments.Read(CompileCliOptions.Names, arguments));

    private AskingCompileCliCommand Command() => new(_world, _world, _world, _world, _console);

    private sealed class World : ICompilerCliCommand, ILoadedCompilerAsker, ILoadedCompilerEnder, ILoadedCompilerStarter
    {
        public LoadedCompilerNote? Note { get; set; }
        public LoadedCompilerAnswer? Answer { get; set; }
        public string? Reason { get; set; }
        public bool TakesLong { get; set; }
        public int ExitCode { get; set; }
        public List<string> Did { get; } = [];

        public string Name => "";

        public FrozenSet<string> Options => CompileCliOptions.Names;

        public int Run(NwcArguments arguments)
        {
            Did.Add("compile");
            return ExitCode;
        }

        public LoadedCompilerAnswer? Ask(NwcArguments arguments, string notePath)
        {
            Assert.Equal("note", notePath);
            if (Note is null) return null;
            Did.Add("ask");
            return Answer;
        }

        public string? End(string notePath, Action<RunningProcess> waits)
        {
            Did.Add($"end {notePath}");
            if (TakesLong) waits(Loaded.Process);
            return Reason;
        }

        public Exception? StartFails { get; set; }

        public void Start(NwcArguments arguments, string notePath, string serverPath)
        {
            Did.Add($"start {notePath} {serverPath}");
            if (StartFails is not null) throw StartFails;
        }
    }
}
