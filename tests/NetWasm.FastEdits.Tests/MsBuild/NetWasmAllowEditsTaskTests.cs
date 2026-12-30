// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Environments;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.MsBuild;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmAllowEditsTaskTests : IDisposable, IBuildEnder, IInputStateFinder, ICodeFileFinder, IEnvironmentNoter, IProgramVersionReader, ISiteMapReader
{
    private static readonly DateTime Started = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private static readonly EnvironmentNote Variables = new(["PATH", "LANG"], "00ff", "digest");

    private readonly TestFolder _folder = new();
    private readonly RecordingBuildEngine _engine = new();
    private List<string> _assemblies = [];
    private SessionNote? _note;
    private Exception? _failure;
    private Guid _version = SessionNote.ThisProgram;
    private string[] _site = ["index.html", "browser/App.wasm", "browser/App.wasm.patch.wasm", "browser/App.wasm.load.wasm"];

    public void Dispose() => _folder.Dispose();

    void IBuildEnder.End(string folder, SessionNote note)
    {
        Assert.Equal(At("obj/edits"), folder);
        if (_failure is not null) throw _failure;
        _note = note;
    }

    // The files that a build had noted.
    ImmutableDictionary<string, FileState> IInputStateFinder.Find(InputsNote note, IEnumerable<string> paths)
    {
        Assert.Equal(("one", _folder.Root), (note.Build, Path.GetDirectoryName(note.OwnFolder)));
        return paths.ToImmutableDictionary(static path => path, static path => new FileState(Path.GetFileName(path).Length, Started));
    }

    IEnumerable<string> ICodeFileFinder.Find(IEnumerable<string> assemblies, string compilerFolder, string buildFolder)
    {
        Assert.Equal((At("sdk/bincore"), At("sdk")), (compilerFolder, buildFolder));
        _assemblies = [.. assemblies];
        return [At("csc.dll")];
    }

    EnvironmentNote IEnvironmentNoter.Note() => Variables;

    Guid IProgramVersionReader.Read(string path)
    {
        Assert.Equal(At("package/edits.dll"), path);
        return _version;
    }

    IEnumerable<string> ISiteMapReader.Read(string path)
    {
        Assert.Equal(At("obj/site.json"), path);
        return _site;
    }

    private string At(string name) => Path.Combine(_folder.Root, name.Replace('/', Path.DirectorySeparatorChar));

    private NetWasmAllowEditsTask Task() => Fill(new(this, this, this, this, this, this));

    private NetWasmAllowEditsTask Fill(NetWasmAllowEditsTask task)
    {
        _folder.Write("obj/csharp.json", JsonSerializer.Serialize(new CSharpNote(["/out:App.dll"], "digest", Started), SessionNoteJsonContext.Default.CSharpNote));
        WriteInputs("one");
        _folder.Write("obj/nwc.rsp", "-target:exe");
        _folder.Write("obj/site.json", JsonSerializer.Serialize(new SiteMap(_site.ToDictionary(static file => file, At))));
        (task.BuildEngine, task.Folder, task.Identity, task.Program) = (_engine, At("obj/edits"), "one", "package/edits.dll");
        task.Project = "App.csproj";
        (task.ProjectDirectory, task.Assembly, task.CSharpNotePath) = (_folder.Root, "obj/App.dll", At("obj/csharp.json"));
        task.InputsNotePath = At("obj/inputs.json");
        (task.CompilerFolder, task.BuildFolder) = (At("sdk/bincore"), At("sdk"));
        (task.NwcPath, task.NwcArgumentsPath, task.DotNetPath) = ("tools/nwc", "obj/nwc.rsp", "dotnet/dotnet");
        (task.CoreModulePath, task.InteropManifestPath, task.CompilerMetadataPath) = ("obj/App.core.wasm", "obj/interop.json", "obj/metadata.json");
        (task.ModulePath, task.ModuleSitePath, task.StartupPath) = ("obj/App.wasm", "browser/App.wasm", "obj/startup.json");
        (task.RecordPath, task.RecordSitePath) = ("obj/record.json", "browser/record.json");
        task.SiteMapPath = "obj/site.json";
        _folder.Write("obj/site.json.compiling", $"{At("a.cs")}\n{At("page.axaml")}\n");
        task.WatchedListPath = "obj/site.json.compiling";
        task.OutputFolder = "bin/Debug/";
        task.Files = [new TaskItem("App.csproj"), new TaskItem(At("App.csproj"))];
        task.Folders = [new TaskItem(_folder.Root), new TaskItem("../shared")];
        // A build writes its own under obj, and a target may give the full path.
        (task.Sources, task.NamedSources) = ([new TaskItem("a.cs"), new TaskItem(At("obj/info.cs"))], [new TaskItem(At("a.cs")), new TaskItem("excluded.cs")]);
        return task;
    }

    private void WriteInputs(string build) =>
        _folder.Write("obj/inputs.json", JsonSerializer.Serialize(new InputsNote(build, Started, At("obj"), ImmutableDictionary<string, NotedInput>.Empty), SessionNoteJsonContext.Default.InputsNote));

    [Fact]
    public void LeavesWhatAnEditNeeds()
    {
        Assert.True(Task().Execute());

        var note = _note!;
        Assert.Equal(_version, note.Program);
        Assert.Equal(("one", "App", "digest", Started), (note.Identity, note.Build.AssemblyName, note.CompilerOutput, note.CompileStarted));
        Assert.Equal((At("sdk/bincore"), At("sdk"), _folder.Root, At("obj/App.dll")), (note.CompilerFolder, note.BuildFolder, note.ProjectFolder, note.Assembly));
        Assert.Equal(At("obj"), note.OwnFolder);
        Assert.Equal(["/out:App.dll"], note.CompilerArguments);
        Assert.Equal((At("tools/nwc"), "@" + At("obj/nwc.rsp"), _folder.Root), (note.Build.Nwc.Program, Assert.Single(note.Build.Nwc.Arguments), note.Build.Nwc.Folder));
        Assert.Same(Variables, note.Variables);
        Assert.Empty(note.Build.Nwc.Environment);
        Assert.Equal(new(At("obj/App.core.wasm"), At("obj/interop.json"), At("obj/metadata.json"), At("obj/App.wasm"), "browser/App.wasm", null, null, At("obj/startup.json"), At("obj/record.json"), "browser/record.json"), note.Build.Site);
        Assert.Null(note.XamlTask);
        Assert.Equal([_folder.Root, Path.GetFullPath(At("../shared"))], note.Folders);
        // Another nwc.rsp comes only from a build.
        Assert.Equal(new[] { At("App.csproj"), At("obj/nwc.rsp") }.Order(), note.Inputs.Keys.Order());
        Assert.Equal(new("App.csproj".Length, Started), note.Inputs[At("App.csproj")]);
        Assert.Equal([At("csc.dll")], note.Code.Keys);
        Assert.Empty(_assemblies);
    }

    [Fact]
    public void HasWhatANewFileNeeds()
    {
        Assert.True(Task().Execute());
        Assert.Null(_note!.Build.Evaluation);
        var task = Task();
        task.TakesNewFiles = true;
        task.Properties = [new TaskItem("Text", new Dictionary<string, string> { ["Value"] = "a%253Bb" }), new TaskItem("Empty", new Dictionary<string, string> { ["Value"] = "" })];
        task.Found = [new TaskItem("sub"), new TaskItem("obj/made")];

        Assert.True(task.Execute());

        var evaluation = _note.Build.Evaluation!;
        Assert.Equal((At("dotnet/dotnet"), At("sdk"), At("App.csproj"), At("obj")), (evaluation.DotNet, evaluation.BuildFolder, evaluation.Project, evaluation.OwnFolder));
        Assert.Equal([new("Empty", ""), new("Text", "a%3Bb")], evaluation.Properties.OrderBy(static property => property.Key));
        Assert.Equal([At("sub")], evaluation.Found);
    }

    // Also where a new C# file needs a build. A build writes what is in its own folders.
    [Fact]
    public void WhatTheBuildDidNotFindIsAnInput()
    {
        var task = Task();
        task.Missing = [new TaskItem("Directory.Build.props"), new TaskItem("obj/none.props"), new TaskItem(Path.Combine(task.OutputFolder, "none.json"))];

        Assert.True(task.Execute());

        Assert.Equal([At("Directory.Build.props")], _note!.Inputs.Where(static input => input.Value == FileState.Missing).Select(static input => input.Key));
    }

    [Fact]
    public void HasAvaloniasTaskAndTheNames()
    {
        var task = Task();
        (task.XamlTaskPath, task.TypeSymbolsPath, task.MethodSymbolsPath) = (At("avalonia.dll"), "obj/types.txt", "obj/methods.txt");
        task.XamlTaskValues = [Item("CreateSourceInfo", "Value", "true"), Item("SignAssembly", "Value", "")];
        task.XamlTaskFiles = [Item("one.dll", "Parameter", "References"), Item("two.dll", "Parameter", "References"), Item(".editorconfig", "Parameter", "AnalyzerConfigFiles")];
        task.Analyzers = [new TaskItem(At("analyzer.dll"))];

        Assert.True(task.Execute());

        var xaml = _note!.XamlTask!;
        Assert.Equal(At("avalonia.dll"), xaml.File);
        // The task would not take an empty text for a value of another type.
        Assert.Equal(("CreateSourceInfo", "true"), (Assert.Single(xaml.Values).Key, xaml.Values["CreateSourceInfo"]));
        Assert.Equal([At("one.dll"), At("two.dll")], xaml.Files["References"]);
        Assert.Equal([At(".editorconfig")], xaml.Files["AnalyzerConfigFiles"]);
        Assert.Equal((At("obj/types.txt"), At("obj/methods.txt")), (_note.Build.Site.TypeSymbols, _note.Build.Site.MethodSymbols));
        Assert.Equal([At("analyzer.dll"), At("avalonia.dll")], _assemblies);

        static ITaskItem Item(string name, string metadata, string value) => new TaskItem(name, new Dictionary<string, string> { [metadata] = value });
    }

    [Fact]
    public void AnNwcThatIsNoProgramRunsOnDotNet()
    {
        var task = Task();
        task.NwcPath = "tools/nwc.dll";

        Assert.True(task.Execute());

        Assert.Equal(At("dotnet/dotnet"), _note!.Build.Nwc.Program);
        Assert.Equal([At("tools/nwc.dll"), "@" + At("obj/nwc.rsp")], _note.Build.Nwc.Arguments);
    }

    public static TheoryData<Exception> Failures() => [new IOException("denied"), new UnauthorizedAccessException("denied"), new JsonException("denied"), new BadImageFormatException("denied")];

    // The build is as good as any other.
    [Theory]
    [MemberData(nameof(Failures))]
    public void WhatGoesWrongCostsOnlyTheEdits(Exception failure)
    {
        _failure = failure;

        Assert.True(Task().Execute());

        Assert.Equal("NetWasm: The next edits of C# need whole builds: denied", Assert.Single(_engine.Messages));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"Arguments\":[\"/out")]
    public void WithoutTheCompilersNoteThereAreNoEdits(string left)
    {
        var task = Task();
        _folder.Write("obj/csharp.json", left);

        Assert.True(task.Execute());

        Assert.Null(_note);
        Assert.StartsWith($"NetWasm: The next edits of C# need whole builds: {At("obj/csharp.json")} is damaged: ", Assert.Single(_engine.Messages), StringComparison.Ordinal);
    }

    // The files that are there can be of an earlier build.
    [Theory]
    [InlineData("disk full", null, null)]
    [InlineData("", "disk full", null)]
    [InlineData("", "", "disk full")]
    public void ANoteThatTheBuildCouldNotLeaveCostsOnlyTheEdits(string? inputs, string? csharp, string? nwc)
    {
        var task = Task();
        (task.InputsFailure, task.CSharpFailure, task.NwcFailure) = (inputs, csharp, nwc);

        Assert.True(task.Execute());

        Assert.Null(_note);
        Assert.Equal("NetWasm: The next edits of C# need whole builds: disk full", Assert.Single(_engine.Messages));
    }

    [Fact]
    public void WithoutNwcsArgumentsThereAreNoEdits()
    {
        var task = Task();
        File.Delete(At("obj/nwc.rsp"));

        Assert.True(task.Execute());

        AssertNamesBothPackages("The step of nwc left no arguments for an edit.");
    }

    // An input that changed since that build would count as known.
    [Fact]
    public void TheInputsOfAnotherBuildDoNotCount()
    {
        var task = Task();
        WriteInputs("two");

        Assert.True(task.Execute());

        Assert.Null(_note);
        Assert.Contains("inputs.json is of another build.", Assert.Single(_engine.Messages), StringComparison.Ordinal);
    }

    // The note would be of the old tasks, and the program in the package the new one.
    [Fact]
    public void AnMSBuildWithTheTasksOfAnotherPackageLeavesNothing()
    {
        _version = Guid.NewGuid();

        Assert.True(Task().Execute());

        AssertNamesBothPackages("The tasks are of another version of NetWasm.");
    }

    // The first edit would be lost. An MSBuild with the build files of another package may do so.
    [Theory]
    [InlineData("obj/site.json", "browser/App.wasm.patch.wasm")]
    [InlineData("obj/site.json", "browser/App.wasm.load.wasm")]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void ASiteWithoutThePatchesLeavesNothing(string? map, string missing)
    {
        _site = [.. _site.Where(file => file != missing)];
        var task = Task();
        task.SiteMapPath = map;

        Assert.True(task.Execute());

        AssertNamesBothPackages("The site's files do not include the patches of an edit.");
    }

    private void AssertNamesBothPackages(string reason)
    {
        Assert.Null(_note);
        Assert.Equal($"NetWasm: The next edits of C# need whole builds: {reason} MSBuild loaded {typeof(NetWasmAllowEditsTask).Assembly.Location}, and the project uses {At("package/edits.dll")}. " +
            "\"dotnet build-server shutdown\" ends an MSBuild that still has another package.", Assert.Single(_engine.Messages));
    }

    [Theory]
    [InlineData("The target Make uses C# files.", false, "The target Make uses C# files. If the page")]
    // A new file like it would not be noticed.
    [InlineData("", true, "other.cs")]
    public void AProjectThatEditsCannotKeepUpWithHasNone(string obstacle, bool addsSource, string reason)
    {
        var task = Task();
        task.Obstacle = obstacle;
        if (addsSource) task.Sources = [.. task.Sources, new TaskItem("other.cs")];

        Assert.True(task.Execute());

        Assert.Null(_note);
        Assert.Contains(reason, Assert.Single(_engine.Messages), StringComparison.Ordinal);
    }

    // The .NET SDK leaves out only bin and obj when it looks for the project's files. Each build changes its own output, and would be
    // followed by another one: up to five with a project that builds into out.
    [Fact]
    public void WhatTheBuildWritesIsNoInputOfAnEdit()
    {
        var task = Task();
        task.OutputFolder = "out/";
        // Another project may build into the same folder. Its assembly is an input wherever it is, also if an item names it too.
        task.Files = [.. task.Files, new TaskItem("out/Library.dll")];
        task.Items = [new TaskItem("out/App.raw-bindings.json"), new TaskItem("out/Library.dll"), new TaskItem("out.txt")];
        foreach (var file in task.Items) _folder.Write(file.ItemSpec, "text");

        Assert.True(task.Execute());

        Assert.Equal(new[] { At("App.csproj"), At("obj/nwc.rsp"), At("out.txt"), At("out/Library.dll") }.Order(), _note!.Inputs.Keys.Order());
    }

    // There nothing tells them apart.
    [Theory]
    [InlineData("./")]
    [InlineData("../")]
    public void AProjectThatBuildsIntoItsOwnFolderHasNoEdits(string output)
    {
        var task = Task();
        task.OutputFolder = output;

        Assert.True(task.Execute());

        Assert.Null(_note);
        Assert.Contains($"need whole builds: The build writes into {Path.GetFullPath(At(output))}, where the project's own files are.", Assert.Single(_engine.Messages), StringComparison.Ordinal);
    }

    // dotnet watch would leave the C# files to a server that does not watch them. This happened to a project below a folder named bin,
    // when the list left out each file with bin or obj anywhere in its path, and to one in the project's own Models/bin.
    [Theory]
    [InlineData("", "The list of the C# files to watch is empty.")]
    [InlineData("page.axaml", "The list of the C# files to watch is empty.")]
    [InlineData("a.cs", "The list of the C# files to watch lacks Models/bin/b.cs.")]
    [InlineData(null, "site.json.compiling")]
    public void ASourceThatNobodyWouldWatchLeavesNothing(string? watched, string reason)
    {
        var task = Task();
        task.Sources = [.. task.Sources, new TaskItem("Models/bin/b.cs")];
        task.NamedSources = [.. task.NamedSources, new TaskItem("Models/bin/b.cs")];
        if (watched is null) File.Delete(At("obj/site.json.compiling"));
        else _folder.Write("obj/site.json.compiling", watched.Length == 0 ? "" : At(watched) + "\n");

        Assert.True(task.Execute());

        Assert.Null(_note);
        var message = Assert.Single(_engine.Messages);
        Assert.StartsWith("NetWasm: The next edits of C# need whole builds: ", message, StringComparison.Ordinal);
        Assert.Contains(reason.Replace("Models/bin/b.cs", At("Models/bin/b.cs"), StringComparison.Ordinal), message, StringComparison.Ordinal);
    }

    // With the services a build has, and what the process reads.
    [Fact]
    public void TheProcessReadsIt()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has other rules for the build's note.");
        var end = new NetWasmEndEditsTask { BuildEngine = _engine, Folder = At("obj/edits"), Output = At("obj/App.core.wasm") };
        Assert.True(end.Execute());
        _folder.Write("sdk/bincore/csc.dll", "");
        var task = Fill(new NetWasmAllowEditsTask());
        (task.Identity, task.Program) = (end.Identity, typeof(NetWasmAllowEditsTask).Assembly.Location);
        WriteInputs(end.Identity);

        Assert.True(task.Execute());

        Assert.Empty(_engine.Messages);
        var note = new SessionNoteReader(At("obj/edits"), OwnFiles.Reader()).Read();
        Assert.Equal((end.Identity, "digest"), (note.Identity, note.CompilerOutput));
        Assert.Equal([At("sdk/bincore/csc.dll")], note.Code.Keys);
        Assert.Contains("PATH", note.Variables.Names);
        // No value of a variable is in a file.
        Assert.DoesNotContain(Environment.GetEnvironmentVariable("PATH")!, File.ReadAllText(At("obj/edits/fast-edit.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsServices()
    {
        Assert.Throws<ArgumentNullException>("builds", () => new NetWasmAllowEditsTask(null!, this, this, this, this, this));
        Assert.Throws<ArgumentNullException>("inputs", () => new NetWasmAllowEditsTask(this, null!, this, this, this, this));
        Assert.Throws<ArgumentNullException>("code", () => new NetWasmAllowEditsTask(this, this, null!, this, this, this));
        Assert.Throws<ArgumentNullException>("environment", () => new NetWasmAllowEditsTask(this, this, this, null!, this, this));
        Assert.Throws<ArgumentNullException>("versions", () => new NetWasmAllowEditsTask(this, this, this, this, null!, this));
        Assert.Throws<ArgumentNullException>("maps", () => new NetWasmAllowEditsTask(this, this, this, this, this, null!));
    }
}
