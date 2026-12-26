// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Tasks.ConstantRegexes;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class ConstantRegexTaskTests
{
    private readonly RecordingBuildEngine _engine = new();
    private readonly Calls _calls = new();
    private readonly Source _source = new();
    private readonly Replacements _replacements = new();
    private readonly Files _files = new();

    [Fact]
    public void DeclaresThePatternsTheGeneratorAccepts()
    {
        _calls.Found = [Call("a"), Call("("), Call("b")];
        var task = Declarations("app.dll", "package.dll", "app.dll");

        Assert.True(task.Execute());
        Assert.True(task.HasDeclarations);
        Assert.Equal([Path.GetFullPath("app.dll"), Path.GetFullPath("package.dll")], _calls.Assemblies);
        Assert.Equal(["a", "b", "a", "b"], _source.Patterns);
        Assert.Equal([("regexes.cs", "source")], _files.Written);
    }

    [Fact]
    public void WritesNothingWithoutAPattern()
    {
        _calls.Found = [Call("(")];
        var task = Declarations("app.dll");

        Assert.True(task.Execute());
        Assert.False(task.HasDeclarations);
        Assert.Empty(_files.Written);
    }

    [Fact]
    public void ListsTheReplacementsForTheCompiler()
    {
        var method = new CallReplacementMethod("Generated", Guid.Empty, 0x06000002);
        _replacements.Found = [new(new("App", Guid.Empty, 0x06000001), 5, method)];
        var task = List("app.dll", "app.dll");

        Assert.True(task.Execute());
        Assert.Equal([Path.GetFullPath("app.dll")], _replacements.Assemblies);
        Assert.Equal("generated.dll", _replacements.Generated);
        Assert.Equal([("list.txt", new CallReplacementListWriter().Write(_replacements.Found))], _files.Written);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(BadImageFormatException))]
    public void AnUnreadableAssemblyFailsTheBuild(Type failure)
    {
        _calls.Failure = _replacements.Failure = (Exception)Activator.CreateInstance(failure, "unreadable")!;

        Assert.False(Declarations("app.dll").Execute());
        Assert.False(List("app.dll").Execute());
        Assert.Collection(_engine.Errors,
            error => Assert.Equal("NWSDK125: Could not read the program's constant regex patterns: unreadable", error),
            error => Assert.Equal("NWSDK126: Could not list the calls that use a compiled regex: unreadable", error));
    }

    [Fact]
    public void AnyOtherFailureIsNotHidden()
    {
        _calls.Failure = _replacements.Failure = new InvalidOperationException();

        Assert.Throws<InvalidOperationException>(() => Declarations("app.dll").Execute());
        Assert.Throws<InvalidOperationException>(() => List("app.dll").Execute());
    }

    // As MSBuild makes them, on this test assembly.
    [Fact]
    public void TheTasksRunComposed()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-constant-regex-task-").FullName;
        try
        {
            var source = Path.Combine(directory, "regexes.cs");
            var task = new NetWasmWriteConstantRegexDeclarationsTask
            {
                BuildEngine = _engine,
                Assemblies = [new TaskItem(typeof(ConstantRegexTaskTests).Assembly.Location)],
                SourcePath = source,
            };

            Assert.True(task.Execute());
            Assert.True(task.HasDeclarations);
            Assert.Contains("[GeneratedRegex(", File.ReadAllText(source), StringComparison.Ordinal);
            Assert.False(new NetWasmWriteRegexCallReplacementsTask
            {
                BuildEngine = _engine,
                Assemblies = task.Assemblies,
                GeneratedAssembly = source,
                ListPath = Path.Combine(directory, "list.txt"),
            }.Execute());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void NullActorsAreRejected()
    {
        var validator = new RegexDeclarationValidator();
        var list = new CallReplacementListWriter();

        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteConstantRegexDeclarationsTask(null!, validator, _source, _files));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteConstantRegexDeclarationsTask(_calls, null!, _source, _files));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteConstantRegexDeclarationsTask(_calls, validator, null!, _files));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteConstantRegexDeclarationsTask(_calls, validator, _source, null!));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteRegexCallReplacementsTask(null!, list, _files));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteRegexCallReplacementsTask(_replacements, null!, _files));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteRegexCallReplacementsTask(_replacements, list, null!));
    }

    private NetWasmWriteConstantRegexDeclarationsTask Declarations(params string[] assemblies) =>
        new(_calls, new RegexDeclarationValidator(), _source, _files)
        {
            BuildEngine = _engine,
            Assemblies = [.. assemblies.Select(path => new TaskItem(path))],
            SourcePath = "regexes.cs",
        };

    private NetWasmWriteRegexCallReplacementsTask List(params string[] assemblies) => new(_replacements, new CallReplacementListWriter(), _files)
    {
        BuildEngine = _engine,
        Assemblies = [.. assemblies.Select(path => new TaskItem(path))],
        GeneratedAssembly = "generated.dll",
        ListPath = "list.txt",
    };

    private static ConstantRegexCall Call(string pattern) => new(new("App", Guid.Empty, 0x06000001), 0,
        new(RegexMember.Constructor, ["string"], "void"), new RegexDeclaration(pattern, RegexOptions.None, HasTimeout: false));

    private sealed class Calls : IConstantRegexCallReader
    {
        public ImmutableArray<ConstantRegexCall> Found { get; set; } = [];

        public Exception? Failure { get; set; }

        public List<string> Assemblies { get; } = [];

        public ImmutableArray<ConstantRegexCall> Read(string assemblyPath)
        {
            Assemblies.Add(assemblyPath);
            return Failure is null ? Found : throw Failure;
        }
    }

    private sealed class Source : IGeneratedRegexSourceWriter
    {
        public string[] Patterns { get; private set; } = [];

        public string Write(IEnumerable<ConstantRegexCall> calls)
        {
            Patterns = [.. calls.Select(call => call.Declaration.Pattern)];
            return "source";
        }
    }

    private sealed class Replacements : IRegexCallReplacementReader
    {
        public ImmutableArray<CallReplacement> Found { get; set; } = [];

        public Exception? Failure { get; set; }

        public string[] Assemblies { get; private set; } = [];

        public string? Generated { get; private set; }

        public ImmutableArray<CallReplacement> Read(IEnumerable<string> assemblyPaths, string generatedAssemblyPath)
        {
            (Assemblies, Generated) = ([.. assemblyPaths], generatedAssemblyPath);
            return Failure is null ? Found : throw Failure;
        }
    }

    private sealed class Files : ITextArtifactWriter
    {
        public List<(string Path, string Text)> Written { get; } = [];

        public void Write(string path, string text) => Written.Add((path, text));
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => "test.proj";
        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties, IDictionary targetOutputs) => false;
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message!);
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogWarningEvent(BuildWarningEventArgs e) { }
    }
}
