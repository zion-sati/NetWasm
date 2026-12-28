// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class EditCompilerTests
{
    private const string Name = "0123456789abcdef0123456789abcdef";
    private static readonly NwcArguments Edit = NwcTestArguments.Read(CompileCliOptions.Names,
        ["App.dll", "-out:app.wasm", "-loadpatch+", "-editfolder:edits", $"-edit:{Name}", "-loadedcompiler:note", "-loadedcompilerserver:server"]);
    private readonly World _world = new();

    [Theory]
    [InlineData((int)LoadedCompilerAnswerKind.Compiled, true)]
    [InlineData((int)LoadedCompilerAnswerKind.Dropped, false)]
    [InlineData((int)LoadedCompilerAnswerKind.NotServed, false)]
    [InlineData((int)LoadedCompilerAnswerKind.Replaced, false)]
    public void TheLoadedCompilersWordCounts(int answer, bool isKept)
    {
        _world.Answer = new((LoadedCompilerAnswerKind)answer);

        Assert.Equal(isKept, Compile());

        Assert.Equal(["ask"], _world.Did);
    }

    // One ends after some minutes without an edit.
    [Theory]
    [InlineData(null)]
    [InlineData((int)LoadedCompilerAnswerKind.Ending)]
    public void WhereNoneAnswersItCompilesAndStartsOne(int? answer)
    {
        _world.Answer = answer is { } kind ? new((LoadedCompilerAnswerKind)kind) : null;
        _world.Lines = ["one"];
        _world.Keeps = true;

        Assert.True(Compile());

        // What the next edit follows is written only once it is kept.
        Assert.Equal(["ask", "end", "compile App.dll -out:app.wasm -editfolder:edits", "keep one?", "write 1", "write 2", "start note server"], _world.Did);
    }

    // The answer is the first line. Whatever is said later is text to show, and the edit stays kept.
    [Fact]
    public void AnEditStaysKeptWhereNoneCanStart()
    {
        var console = new RecordingConsole();
        _world.Lines = ["one"];
        _world.StartFails = new NotSupportedException("no access list");
        var verdict = new InputVerdict(console, static () => new StringReader(InputVerdict.Keep), TimeSpan.FromSeconds(30));

        Assert.True(new EditCompiler(_world, _world, _world, _world.Work, verdict, new OptionalLoadedCompilerStarter(_world, console)).Compile(Edit, "note", "server", _world));

        Assert.Equal(["ask", "end", "compile App.dll -out:app.wasm -editfolder:edits", "write 1", "write 2", "start note server"], _world.Did);
        Assert.Equal(2, console.Lines.Count);
        Assert.StartsWith("{", console.Lines[0], StringComparison.Ordinal);
        Assert.Equal("NetWasm: No compiler stays loaded for the next edit: no access list", console.Lines[1]);
    }

    [Fact]
    public void WhatIsNotKeptLeavesNothing()
    {
        _world.Lines = [];

        Assert.False(Compile());

        Assert.Equal(["ask", "end", "compile App.dll -out:app.wasm -editfolder:edits", "keep ?"], _world.Did);
    }

    [Fact]
    public void AFullCompileOrAnErrorIsABuilds()
    {
        Assert.False(Compile());

        Assert.Equal(["ask", "end", "compile App.dll -out:app.wasm -editfolder:edits"], _world.Did);
    }

    // Two compilers would write the same files.
    [Fact]
    public void NothingIsCompiledBesideOneThatStays()
    {
        _world.Reason = "the file can't be read";

        Assert.False(Compile());

        Assert.Equal(["ask", "end"], _world.Did);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var work = _world.Work;
        Assert.Throws<ArgumentNullException>("arguments", () => Compiler().Compile(null!, "note", "server", _world));
        Assert.Throws<ArgumentNullException>("guard", () => Compiler().Compile(Edit, "note", "server", null!));
        Assert.Throws<ArgumentNullException>("asker", () => new EditCompiler(null!, _world, _world, work, _world, _world));
        Assert.Throws<ArgumentNullException>("ender", () => new EditCompiler(_world, null!, _world, work, _world, _world));
        Assert.Throws<ArgumentNullException>("compiles", () => new EditCompiler(_world, _world, null!, work, _world, _world));
        Assert.Throws<ArgumentNullException>("work", () => new EditCompiler(_world, _world, _world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>("verdict", () => new EditCompiler(_world, _world, _world, work, null!, _world));
        Assert.Throws<ArgumentNullException>("starter", () => new EditCompiler(_world, _world, _world, work, _world, null!));
    }

    private bool Compile() => Compiler().Compile(Edit, "note", "server", _world);

    private EditCompiler Compiler() => new(_world, _world, _world, _world.Work, _world, _world);

    private sealed class World : ILoadedCompilerAsker, ILoadedCompilerEnder, IServedCompileRunner, IEditVerdict, ILoadedCompilerStarter, IProjectFilesGuard
    {
        public LoadedCompilerAnswer? Answer { get; set; }
        public string? Reason { get; set; }
        public ImmutableArray<string>? Lines { get; set; }
        public bool Keeps { get; set; }
        public Exception? StartFails { get; set; }
        public WorkAfterAnswer Work { get; } = new();
        public List<string> Did { get; } = [];

        public LoadedCompilerReply Ask(NwcArguments arguments, string notePath)
        {
            Assert.Equal("note", notePath);
            Did.Add("ask");
            return new(Answer, null);
        }

        public string? End(string notePath, Action<RunningProcess> waits)
        {
            Assert.Equal("note", notePath);
            Did.Add("end");
            waits(new(7, default, "nwc"));
            return Reason;
        }

        public ImmutableArray<string>? Run(ImmutableArray<string> arguments, LoadedCompilerRequest request, IProjectFilesGuard guard)
        {
            Assert.Equal((false, Name), (request.WholeModule, request.Edit));
            Assert.Same(this, guard);
            Did.Add($"compile {string.Join(' ', arguments.OrderBy(static argument => argument.StartsWith('-')))}");
            if (Lines is null) return null;
            Work.Steps.Enqueue(() => Did.Add("write 1"));
            Work.Steps.Enqueue(() => Did.Add("write 2"));
            return Lines;
        }

        bool IEditVerdict.Keeps(LoadedCompilerAnswer answer)
        {
            Assert.Equal(LoadedCompilerAnswerKind.Compiled, answer.Kind);
            Did.Add($"keep {string.Join(' ', answer.Lines)}?");
            return Keeps;
        }

        public void Start(NwcArguments arguments, string notePath, string serverPath)
        {
            Assert.Same(Edit, arguments);
            Did.Add($"start {notePath} {serverPath}");
            if (StartFails is not null) throw StartFails;
        }

        public void Check()
        {
        }
    }
}
