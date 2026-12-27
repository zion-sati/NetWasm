// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Security.Cryptography;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Sessions;

// After a build by the C# compiler's own program.
public sealed class SessionOpenerTests : IDisposable, IGeneratorRunner, IBuiltAssemblyReader
{
    private static readonly DateTime Old = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private readonly TestFolder _folder = new();
    private readonly FileStateReader _files = new();
    private readonly string _source;
    private readonly string _input;
    private readonly SessionNote _note;
    private readonly SessionOpener _opener;
    private Action _whileLoading = static () => { };
    private Exception? _another;

    public SessionOpenerTests()
    {
        _source = _folder.Write("a.cs", "public static class C { public static string M() => \"one\"; }");
        File.SetLastWriteTimeUtc(_source, Old);
        _input = _folder.Write("App.csproj", "");
        var arguments = _folder.Arguments("a.cs");
        var (ok, output) = _folder.Compile(arguments);
        Assert.True(ok, output);
        _note = new(new("", ImmutableDictionary<string, FileState>.Empty, "App", new("", [], "", ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", "")),
            "", "", [.. arguments], _folder.Root, Convert.ToHexStringLower(SHA256.HashData(_folder.Output("App.dll"))), Old.AddSeconds(1), Path.Combine(_folder.Root, "out", "App.dll"), null,
            ImmutableDictionary<string, FileState>.Empty.Add(_input, _files.Read(_input)!.Value), ImmutableDictionary<string, FileState>.Empty.Add("/sdk/csc.dll", new(1, Old)));
        var (texts, arguments2) = (new SourceTextReader(), new CompilerArgumentReader());
        _opener = new(new InputChecker(_files), arguments2, _files, new ProjectLoader(arguments2, texts, new AnalyzerReader(static files => new AnalyzerAssemblyLoader(TestFolder.CompilerFolder, new AnalyzerFileFinder(files)))),
            this, new AssemblyEmitter(new Win32ResourceFactory(), texts), this, TimeProvider.System);
    }

    public void Dispose() => _folder.Dispose();

    GeneratedProject IGeneratorRunner.Run(LoadedProject project)
    {
        _whileLoading();
        return new GeneratorRunner().Run(project);
    }

    RewrittenAssembly IBuiltAssemblyReader.Read(SessionNote note, EmittedAssembly output, CancellationToken cancellationToken) =>
        _another is { } failure ? throw failure : new RewrittenAssemblyReader(new AssemblyOutliner()).Read(output, output);

    private NetWasm.FastEdits.Edits.SessionState Open(SessionNote? note = null) => _opener.Open(note ?? _note, TestContext.Current.CancellationToken);

    [Fact]
    public void StartsWhereTheBuildEnded()
    {
        var state = Open();

        Assert.Equal(_folder.Output("App.dll"), state.Shown.Assembly);
        Assert.Equal(state.Shown.Assembly, state.Built.Result.Assembly);
        Assert.Empty(state.Built.Rewritten);
        Assert.Same(_note.Build, state.Build);
        // An edit looks at both before it is placed.
        Assert.Equal(new[] { _input, "/sdk/csc.dll" }.Order(), state.Inputs.Keys.Order());
        Assert.Equal(new(_files.Read(_source)!.Value, IsYoung: false), Assert.Single(state.Sources.States).Value);
        Assert.Equal(_source, Assert.Single(state.Sources.States).Key);
        // Nothing to do until a file is saved.
        Assert.Same(state.Sources, new SourceRefresher(_files, new SourceReplacer(new SourceTextReader()), new Pauser(), TimeProvider.System).Refresh(state.Sources, TestContext.Current.CancellationToken));
    }

    // It may be saved again within one step of the clock.
    [Fact]
    public void AYoungSourceIsReadAgain()
    {
        File.SetLastWriteTimeUtc(_source, DateTime.UtcNow);

        Assert.True(Assert.Single(Open(_note with { CompileStarted = DateTime.UtcNow.AddDays(1) }).Sources.States).Value.IsYoung);
    }

    [Fact]
    public void ASourceThatTheBuildMayNotHaveNeedsABuild()
    {
        File.SetLastWriteTimeUtc(_source, _note.CompileStarted);

        Assert.Throws<BuildNeededException>(() => Open());
    }

    [Fact]
    public void ASourceThatIsGoneNeedsABuild()
    {
        File.Delete(_source);

        Assert.Throws<BuildNeededException>(() => Open());
    }

    [Theory]
    [InlineData("a.cs")]
    [InlineData("App.csproj")]
    public void AFileThatIsSavedMeanwhileNeedsABuild(string file)
    {
        _whileLoading = () => _folder.Write(file, "enum E { }");

        Assert.Throws<BuildNeededException>(() => Open());
        // It is the reason for whatever else is found.
        _another = new NoFastEditsException("");
        Assert.Throws<BuildNeededException>(() => Open());
    }

    [Fact]
    public void AnotherAssemblyOfTheBuildEndsFastEdits()
    {
        _another = new NoFastEditsException("");

        Assert.Same(_another, Assert.Throws<NoFastEditsException>(() => Open()));
    }

    [Fact]
    public void ASourceThatIsDeletedMeanwhileNeedsABuild()
    {
        _whileLoading = () => File.Delete(_source);

        Assert.Throws<BuildNeededException>(() => Open());
    }

    // Such as a source that was put back with its old time, or another compiler.
    [Fact]
    public void AnotherOutputOfTheCompilerEndsFastEdits()
    {
        Assert.Contains("C# compiler", Assert.Throws<NoFastEditsException>(() => Open(_note with { CompilerOutput = "0" })).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsANote() => Assert.Throws<ArgumentNullException>("note", () => _opener.Open(null!, TestContext.Current.CancellationToken));
}
