// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Projects;
using NetWasm.FastEdits.Tests.Projects;

namespace NetWasm.FastEdits.Tests.Files;

/// <summary>With projects of the .NET SDK, the MSBuild of the build, and real builds to compare with.</summary>
public sealed class SourceFinderTests : IDisposable
{
    private const string Shared = "<ItemGroup><Compile Include=\"../shared/**/*.cs\" LinkBase=\"s\" /></ItemGroup>";
    private static readonly string BuildFolder = Path.GetFullPath(Path.Combine(TestFolder.CompilerFolder, "../.."));
    private readonly TestFolder _folder = new();
    private int _written;

    // Without it the library of MSBuild looks for the program that runs it.
    static SourceFinderTests() => MSBuildFolder.Use();

    public void Dispose() => _folder.Dispose();

    private string At(string path) => Path.GetFullPath(Path.Combine(_folder.Root, "app", path));

    private void Write(params string[] files)
    {
        foreach (var file in files) _folder.Write(Path.Combine("app", file), $"public class C{_written++} {{ public string M() => \"{file}\"; }}");
    }

    private void Project(string content = "") => _folder.Write("app/App.csproj",
        $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>{content}</Project>");

    private ProjectEvaluation Evaluation(params (string Name, string Value)[] properties) =>
        new("dotnet", BuildFolder, At("App.csproj"), properties.ToImmutableDictionary(static property => property.Name, static property => property.Value), At("obj"), []);

    // What a build gives the C# compiler. Its assembly is under obj then.
    private string[] Build(ProjectEvaluation project)
    {
        using var process = Process.Start(new ProcessStartInfo(project.DotNet, [Path.Combine(project.BuildFolder, "MSBuild.dll"), project.Project, "-nologo", "-restore", "-t:Compile", "-getItem:CscCommandLineArgs", "-nodeReuse:false",
            "-p:ProvideCommandLineArgs=true", "-p:UseSharedCompilation=false", "-p:NuGetAudit=false", "-p:BuildingProject=true", .. project.Properties.Select(static property => $"-p:{property.Key}=\"{property.Value}\"")])
        { WorkingDirectory = At("."), RedirectStandardOutput = true })!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output);
        using var read = JsonDocument.Parse(output);
        return [.. read.RootElement.GetProperty("Items").GetProperty("CscCommandLineArgs").EnumerateArray().Select(static item => item.GetProperty("Identity").GetString()!)];
    }

    private ProjectSources Load(string[] arguments)
    {
        var project = new ProjectLoader(new CompilerArgumentReader(), new SourceTextReader(), new AnalyzerReader(static files => new AnalyzerAssemblyLoader(TestFolder.CompilerFolder, new AnalyzerFileFinder(files)))).Load(arguments, At("."));
        return Refresh(new(project, project.Sources.SyntaxTrees.ToImmutableDictionary(static tree => tree.FilePath, static _ => new SourceState(default, IsYoung: true))));
    }

    private static ProjectSources Refresh(ProjectSources sources) =>
        new SourceRefresher(new FileStateReader(), new SourceReplacer(new SourceTextReader()), new Pauser(), TimeProvider.System).Refresh(sources, TestContext.Current.CancellationToken);

    private static async Task<ProjectSources> Find(ProjectEvaluation? project, ProjectSources sources) => (await Find(project, sources, ImmutableDictionary<string, FileState>.Empty)).Sources;

    private static Task<FoundSources> Find(ProjectEvaluation? project, ProjectSources sources, ImmutableDictionary<string, FileState> inputs) =>
        new SourceFinder(new ProjectItemReader(), new SourceLister(new SourceTextReader()), new SearchedFileFinder()).FindAsync(project, sources, inputs, TestContext.Current.CancellationToken);

    private static Task<BuildNeededException> Refused(ProjectEvaluation? project, ProjectSources sources) => Assert.ThrowsAsync<BuildNeededException>(() => Find(project, sources));

    // Wherever a file is new, the assembly and its symbols are those of a build that knows it.
    [Theory]
    [InlineData("", "a.cs")]
    [InlineData("", "n.cs")]
    [InlineData("", "z.cs")]
    [InlineData("", "sub/n.cs")]
    [InlineData("", "new/deep/n.cs", "new/a.cs")]
    // A folder has them in another order on each system.
    [InlineData("", "Zeta.cs", "alpha.cs", "_one.cs", "a-b.cs", "aB.cs", "10.cs", "9.cs", "\u00e9.cs", "sub/B.cs", "sub/a.cs")]
    [InlineData("", "with space.cs", "a;b.cs", "a'b.cs", "new folder/n.cs")]
    [InlineData("<ItemGroup><Compile Remove=\"sub/**\" /><Compile Include=\"sub/keep/*.cs\" /></ItemGroup>", "sub/n.cs", "sub/keep/n.cs", "a.cs")]
    [InlineData("<ItemGroup Condition=\"'$(Extra)' == 'a;b%'\"><Compile Remove=\"m.cs;x*.cs\" /><Compile Include=\"m.cs;x*.cs\" /></ItemGroup>", "x.cs", "o.cs")]
    [InlineData(Shared, "../shared/n.cs", "a.cs")]
    public async Task TheAssemblyIsThatOfABuild(string content, params string[] added)
    {
        Project(content);
        Write("b.cs", "m.cs", "of the build.cs", "sub/m.cs", "sub/keep/m.cs", "y.cs", "../shared/m.cs");
        var project = Evaluation(("Extra", "a%3Bb%25"), ("Configuration", "Debug"), ("Nothing", ""));
        var loaded = Load(Build(project));
        Write(added);

        var now = Refresh(await Find(project, loaded));

        AssertIsThatOfABuild(project, now);
        // Everything is known from here on.
        Assert.Same(now, await Find(project, now));
    }

    [Theory]
    [InlineData("", new[] { "b.cs" }, new string[0])]
    [InlineData("", new[] { "y.cs", "sub/m.cs", "sub/keep/m.cs" }, new string[0])]
    // Renamed, with another place or in the same one.
    [InlineData("", new[] { "m.cs" }, new[] { "a.cs" })]
    [InlineData("", new[] { "m.cs", "y.cs" }, new[] { "K.cs", "n.cs", "sub/y.cs" })]
    [InlineData(Shared, new[] { "../shared/m.cs", "b.cs" }, new[] { "../shared/n.cs" })]
    public async Task WithoutADeletedFileTheAssemblyIsThatOfABuildToo(string content, string[] deleted, string[] added)
    {
        Project(content);
        Write("b.cs", "m.cs", "of the build.cs", "sub/m.cs", "sub/keep/m.cs", "y.cs", "../shared/m.cs");
        var project = Evaluation();
        var loaded = Load(Build(project));
        foreach (var file in deleted) File.Delete(At(file));
        Write(added);

        var now = Refresh(await Find(project, loaded));

        AssertIsThatOfABuild(project, now);
        Assert.Equal(deleted.Length, now.Gone.Count);
        Assert.Same(now, await Find(project, now));
        // Each that comes back is in its place again.
        foreach (var file in added) File.Delete(At(file));
        Write(deleted);
        now = Refresh(await Find(project, now));
        AssertIsThatOfABuild(project, now);
        Assert.Equal(added.Length, now.Gone.Count);
    }

    // Where the file system takes both names for one file, as on macOS, the old one still seems to be there, and a build decides.
    [Fact]
    public async Task ARenameThatOnlyChangesCaseIsServedWhereTheNamesDiffer()
    {
        Project();
        Write("b.cs", "m.cs");
        var areOne = File.Exists(At("M.cs"));
        var project = Evaluation();
        var loaded = Load(Build(project));
        File.Delete(At("m.cs"));
        Write("M.cs");

        if (areOne)
        {
            Assert.EndsWith("m.cs any more.", (await Assert.ThrowsAsync<BuildNeededException>(() => Find(project, loaded))).Message, StringComparison.Ordinal);
            return;
        }
        AssertIsThatOfABuild(project, Refresh(await Find(project, loaded)));
    }

    private void AssertIsThatOfABuild(ProjectEvaluation project, ProjectSources now)
    {
        var emitted = TestFolder.Emit(new GeneratorRunner().Run(now.Project));
        // The version of the .NET that runs the C# compiler is in the symbols, so it runs once more on that of the tests.
        var (ok, output) = _folder.CompileIn(At("."), Build(project));
        Assert.True(ok, output);
        Assert.Equal(File.ReadAllBytes(At("obj/Debug/net10.0/App.dll")), emitted.Assembly.AsSpan());
        Assert.Equal(File.ReadAllBytes(At("obj/Debug/net10.0/App.pdb")), emitted.Symbols.AsSpan());
    }

    // It is gone for the C# compiler, and what is still there is left to a build.
    [Fact]
    public async Task AFileThatComesBackMayBeNoneOfTheProjects()
    {
        Project("<ItemGroup><Compile Remove=\"c.cs\" /></ItemGroup>");
        var loaded = Loaded("b.cs", "c.cs");
        Assert.Contains("does not name", (await Refused(Evaluation(), loaded)).Message, StringComparison.Ordinal);
        File.Delete(At("c.cs"));
        var without = await Find(Evaluation(), loaded);
        Assert.Equal([At("c.cs")], without.Gone);
        Write("c.cs");

        var now = await Find(Evaluation(), without);

        Assert.Empty(now.Gone);
        Assert.Same(without.Project, now.Project);
    }

    // It is asked for once, and an editor's own file is gone by then.
    [Fact]
    public async Task AFileThatIsNoneOfTheProjectChangesNothing()
    {
        Project("<ItemGroup><Compile Remove=\"out/**\" /></ItemGroup>");
        Write("b.cs");
        var loaded = Loaded("b.cs");
        Write("out/n.cs", "obj/n.cs", ".hidden/n.cs");

        Assert.Same(loaded, await Find(Evaluation(), loaded));
    }

    // The file is empty when it is found, and has its text by the time it counts.
    [Fact]
    public async Task ATextThatIsStillBeingWrittenCountsOnceItIsThere()
    {
        Project();
        Write("b.cs");
        var loaded = Loaded("b.cs");
        _folder.Write("app/a.cs", "");
        var found = await Find(Evaluation(), loaded);
        Assert.Equal(["", "// b"], Refresh(found).Project.Sources.SyntaxTrees.Select(static tree => tree.ToString()));
        _folder.Write("app/a.cs", "// a");

        Assert.Equal(["// a", "// b"], Refresh(found).Project.Sources.SyntaxTrees.Select(static tree => tree.ToString()));
    }

    // Loads the project as a build of these files had it, but for the time that a build takes.
    private ProjectSources Loaded(params string[] files)
    {
        foreach (var file in files) _folder.Write(Path.Combine("app", file), "// " + Path.GetFileNameWithoutExtension(file));
        return Load(_folder.Arguments([.. files]));
    }

    [Theory]
    [InlineData("<ItemGroup><Content Include=\"*.cs\" /></ItemGroup>", "makes more of")]
    [InlineData("<ItemGroup><AdditionalFiles Include=\"*.cs\" /></ItemGroup>", "makes more of")]
    [InlineData("<ItemGroup><Compile Remove=\"b.cs\" /></ItemGroup>", "does not name")]
    [InlineData("<ItemGroup><Compile Remove=\"b.cs\" /><Compile Include=\"b.cs\" /></ItemGroup>", "in another place")]
    [InlineData("<ItemGroup><Compile Include=\"B.cs\" /></ItemGroup>", "in another place")]
    [InlineData("<ItemGroup><Compile Include=\"none.cs\" /></ItemGroup>", "none.cs")]
    [InlineData("<ItemGroup>", "MSBuild did not evaluate")]
    public async Task WhatAnEvaluationDoesNotSettleNeedsABuild(string content, string reason)
    {
        Project();
        var loaded = Loaded("b.cs", "c.cs");
        Write("a.cs");
        Project(content);

        Assert.Contains(reason, (await Refused(Evaluation(), loaded)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProjectThatLooksForAFileNeedsABuildOnceItIsGone()
    {
        Project();
        var loaded = Loaded("b.cs");
        Write("sub/a.cs");

        Assert.Equal(2, (await Find(Evaluation() with { Found = [At("sub")] }, loaded)).States.Count);
        Assert.Contains("gone", (await Refused(Evaluation() with { Found = [At("none")] }, loaded)).Message, StringComparison.Ordinal);
        Assert.Contains("only a build can tell", (await Refused(null, loaded)).Message, StringComparison.Ordinal);
    }

    // The C# compiler would say it of the new file in each build.
    [Fact]
    public async Task AWarningAboutTheConfigurationOfTheNewFileNeedsABuild()
    {
        Project();
        _folder.Write("app/.editorconfig", "root = true\n[a.cs]\ndotnet_diagnostic.CS0219.severity = none\ndotnet_diagnostic.CS0168.severity = odd\n");
        _folder.Write("app/b.cs", "// b");
        var loaded = Load(_folder.Arguments("/analyzerconfig:.editorconfig", "b.cs"));
        Write("a.cs");

        Assert.Contains("warns about the configuration", (await Refused(Evaluation(), loaded)).Message, StringComparison.Ordinal);
    }

    // The inputs are those that a build notes. The first look is that before the edit of a file which was there, the second one that with a new file.
    [Theory]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    [InlineData("Directory.Build.rsp")]
    [InlineData("Directory.Packages.props")]
    [InlineData(".editorconfig")]
    [InlineData(".globalconfig")]
    [InlineData("global.json")]
    [InlineData("nuget.config")]
    [InlineData("NuGet.Config")]
    [InlineData("app/packages.lock.json")]
    [InlineData("app/MSBuild.rsp")]
    [InlineData("app/App.csproj.user")]
    public async Task AFileThatAppearsNeedsABuild(string name)
    {
        var loaded = Loaded("b.cs");
        // The tests' own MSBuild cannot load the .NET SDK, so this project has what counts here.
        _folder.Write("app/App.csproj", """<Project><ItemGroup><Compile Include="b.cs" /></ItemGroup><Import Project="$(MSBuildProjectFullPath).user" Condition="Exists('$(MSBuildProjectFullPath).user')" /></Project>""");
        var (files, checker) = (new FileStateReader(), new InputChecker(new FileStateReader()));
        var view = new ProjectViewer(new TargetChecker(), new ConditionFileFinder(), new SearchedFileFinder()).View(At("App.csproj"), new Dictionary<string, string>());
        Project();
        var inputs = view.Files.ToImmutableDictionary(static file => file, file => files.Read(file)!.Value).AddRange(view.Missing.Select(static file => KeyValuePair.Create(file, FileState.Missing)));
        checker.Check(inputs);
        var path = _folder.Write(name, name.EndsWith(".json", StringComparison.Ordinal) ? "{}" : name.EndsWith(".rsp", StringComparison.Ordinal) || name[0] == '.' ? "" : name.StartsWith('n') || name.StartsWith('N') ? "<configuration />" : "<Project />");

        // Where the file system takes them for one file, it may be named as another way to write it.
        Assert.Equal($"{path} is there now.", Assert.Throws<BuildNeededException>(() => checker.Check(inputs)).Message, ignoreCase: true);
        Write("a.cs");
        var found = await Find(Evaluation(), loaded, inputs);
        Assert.Equal($"{path} is there now.", Assert.Throws<BuildNeededException>(() => checker.Check(found.Inputs)).Message, ignoreCase: true);
        File.Delete(path);
        checker.Check(found.Inputs);
    }

    // It comes with the new file, as in a folder that someone copies.
    [Theory]
    [InlineData(".editorconfig")]
    [InlineData(".globalconfig")]
    public async Task AConfigurationThatNoBuildHasReadNeedsOne(string name)
    {
        Project();
        var loaded = Loaded("b.cs");
        Write("new/deep/a.cs");
        var inputs = ImmutableDictionary<string, FileState>.Empty.Add(At(name), FileState.Missing).Add(At("../" + name), FileState.Missing);
        var found = await Find(Evaluation(), loaded, inputs);
        Assert.Equal(FileState.Missing, found.Inputs[At("new/" + name)]);
        Assert.Equal(FileState.Missing, found.Inputs[At("new/deep/" + name)]);
        // One that a build has read and that goes at this moment is still what the build saw.
        Assert.Equal(new(12, default), (await Find(Evaluation(), loaded, inputs.Add(At("new/" + name), new(12, default)))).Inputs[At("new/" + name)]);
        _folder.Write("app/new/" + name, name == ".editorconfig" ? "root = true\n" : "is_global = true\n");

        Assert.Equal($"No build has read {At("new/" + name)}.", (await Assert.ThrowsAsync<BuildNeededException>(() => Find(Evaluation(), loaded, inputs))).Message);

        // One that a build has read counts for the new file as it is.
        Assert.Equal(2, (await Find(Evaluation(), loaded, inputs.Add(At("new/" + name), new(12, default)))).Sources.States.Count);
    }

    [Fact]
    public async Task ANewSaveEndsTheEvaluation()
    {
        Project();
        using var stop = new CancellationTokenSource();
        var reading = new ProjectItemReader().ReadAsync(Evaluation(), stop.Token);
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"Items\":{\"Compile\":[{}]}}")]
    [InlineData("{\"Items\":{\"Compile\":1}}")]
    public async Task AnAnswerThatIsNoneNeedsABuild(string answer)
    {
        // Another program in the place of MSBuild.
        _folder.Write("App.cs", $"static class P {{ static void Main() => System.Console.Write({JsonSerializer.Serialize(answer)}); }}");
        var (ok, output) = _folder.Compile(_folder.Arguments("/target:exe", "App.cs"));
        Assert.True(ok, output);
        File.Move(Path.Combine(_folder.Root, "out", "App.dll"), Path.Combine(_folder.Root, "out", "MSBuild.dll"));
        _folder.Write("out/MSBuild.runtimeconfig.json", JsonSerializer.Serialize(new { runtimeOptions = new { framework = new { name = "Microsoft.NETCore.App", version = Environment.Version.ToString() } } }));

        var failure = await Assert.ThrowsAsync<BuildNeededException>(() => new ProjectItemReader().ReadAsync(Evaluation() with { BuildFolder = Path.Combine(_folder.Root, "out"), Project = Path.Combine(_folder.Root, "App.csproj") }, TestContext.Current.CancellationToken));

        Assert.StartsWith("MSBuild did not say what belongs to", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NeedsAllItIsGiven()
    {
        var lister = new SourceLister(new SourceTextReader());
        var project = _folder.Load(_folder.Arguments());

        await Assert.ThrowsAsync<ArgumentNullException>("sources", () => Find(null, null!));
        await Assert.ThrowsAsync<ArgumentNullException>("inputs", () => Find(null, Load(_folder.Arguments()), null!));
        await Assert.ThrowsAsync<ArgumentNullException>("project", () => new ProjectItemReader().ReadAsync(null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>("project", () => lister.List(null!, [], "obj"));
        Assert.Throws<ArgumentNullException>("named", () => lister.List(project, null!, "obj"));
        // An option for the C# compiler, and not a file.
        Assert.Throws<BuildNeededException>(() => lister.List(project, ["-n.cs"], "obj"));
        Assert.Throws<ArgumentException>("ownFolder", () => lister.List(project, [], ""));
    }
}
