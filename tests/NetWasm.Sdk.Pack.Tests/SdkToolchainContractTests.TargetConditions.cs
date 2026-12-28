// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NetWasm.Sdk.Pack.Tests;

public sealed partial class SdkToolchainContractTests
{
    // MSBuild evaluates a target's condition before it runs the targets the target depends
    // on, so a condition that reads what those targets produce sees it as it was before
    // them: _NetWasmPublishSiteFiles read the site files its own dependencies declare,
    // and published no site without a build that had collected them first.
    [Fact]
    public void NoTargetConditionReadsWhatItsDependenciesProduce()
    {
        var documents = BuildFiles();
        var properties = documents
            .SelectMany(static root => root.Elements().Where(static element => element.Name.LocalName == "PropertyGroup"))
            .SelectMany(static group => group.Elements())
            .ToLookup(static property => property.Name.LocalName, static property => property.Value);
        var targets = documents
            .SelectMany(static root => root.Elements().Where(static element => element.Name.LocalName == "Target"))
            .ToLookup(static target => (string)target.Attribute("Name")!);

        var violations = new List<string>();
        foreach (var target in targets.SelectMany(static group => group))
        {
            var condition = (string?)target.Attribute("Condition");
            var dependsOn = (string?)target.Attribute("DependsOnTargets");
            if (condition is null || dependsOn is null)
            {
                continue;
            }

            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>(TargetNames(dependsOn, properties));
            while (pending.TryPop(out var name))
            {
                if (dependencies.Add(name))
                {
                    foreach (var dependency in targets[name])
                    {
                        foreach (var next in TargetNames((string?)dependency.Attribute("DependsOnTargets") ?? "", properties))
                        {
                            pending.Push(next);
                        }
                    }
                }
            }

            var produced = dependencies.SelectMany(name => targets[name]).SelectMany(Produces).ToHashSet(StringComparer.Ordinal);
            var read = Regex.Matches(condition, @"[@$]\((\w+)").Select(static match => match.Groups[1].Value);
            violations.AddRange(read.Where(produced.Contains).Distinct()
                .Select(name => $"{target.Attribute("Name")!.Value} reads {name}"));
        }

        Assert.Empty(violations);
    }

    // MSBuild sorts every list an item's metadata names by the metadata it reads without a list's name, each into its own
    // batches. A native library is no .wasm, so the .wasm of a site named none of the libraries linked into it.
    [Fact]
    public void NoMetadataSortsAnotherList()
    {
        var violations = BuildFiles()
            .SelectMany(static root => root.Elements().Where(static element => element.Name.LocalName == "Target"))
            .SelectMany(static target => target.Descendants().Where(static element => element.Name.LocalName == "ItemGroup"))
            .SelectMany(static group => group.Elements())
            .SelectMany(static item => item.Elements(), static (item, metadata) => (Name: $"{item.Name.LocalName}.{metadata.Name.LocalName}", Text: (string?)metadata.Attribute("Condition") + metadata.Value))
            .Where(static metadata => Regex.IsMatch(metadata.Text, @"@\(\w+") &&
                Regex.IsMatch(Regex.Replace(metadata.Text, @"@\([^()]*(\([^()]*\)[^()]*)*\)", ""), @"%\(\w+\)"))
            .Select(static metadata => metadata.Name);

        Assert.Empty(violations);
    }

    // dotnet watch starts a build for the files of its evaluation only. The request is the one a page's files and native
    // libraries start theirs with, and a build that did not take it back would be followed by another.
    [Fact]
    public void ABuildTakesTheRequestThatDotnetWatchKnows()
    {
        var targets = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "NetWasm.Sdk", "Sdk", "NetWasm.Toolchain.targets")).Root!;
        var watched = targets.Elements().Where(static element => element.Name.LocalName == "ItemGroup")
            .SelectMany(static group => group.Elements()).Where(static item => item.Name.LocalName == "Watch")
            .Select(static item => (string?)item.Attribute("Include"));
        Assert.Equal(["@(NativeLibrary)", "$(NetWasmSiteMap).request"], watched);

        var take = Assert.Single(targets.Elements(), static element => (string?)element.Attribute("Name") == "_NetWasmTakeBuildRequest");
        Assert.Equal("PrepareForBuild", (string?)take.Attribute("BeforeTargets"));
        Assert.Equal("$(NetWasmSiteMap).request", (string?)Assert.Single(take.Elements()).Attribute("Files"));
    }

    // A file saved while the C# compiler runs is older than the assembly that lacks it, so MSBuild sees nothing to compile.
    [Fact]
    public async Task AFileSavedDuringACompileIsCompiledByTheNextBuild()
    {
        using var folder = new PackTestFixtures.TemporaryDirectory();
        var targets = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "NetWasm.Sdk", "Sdk", "NetWasm.Toolchain.targets")).Root!;
        var note = Assert.Single(targets.Elements(), static element => (string?)element.Attribute("Name") == "_NetWasmNoteCompile");
        var project = Path.Combine(folder.Path, "Late.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup><_NetWasmWatched>true</_NetWasmWatched><NetWasmGuestFramework>true</NetWasmGuestFramework><NetWasmSiteMap>$(MSBuildProjectDirectory)/site.json</NetWasmSiteMap></PropertyGroup>
              <ItemGroup><Compile Include="*.cs" /><AdditionalFiles Include="*.axaml" /><IntermediateAssembly Include="Late.dll" /></ItemGroup>
              {Regex.Replace(note.ToString(), " xmlns=\"[^\"]*\"", "")}
              <Target Name="CoreCompile" Inputs="@(Compile);@(AdditionalFiles)" Outputs="@(IntermediateAssembly)">
                <WriteLinesToFile File="compiles.txt" Lines="one" />
                <Touch Files="@(IntermediateAssembly)" AlwaysCreate="true" />
              </Target>
            </Project>
            """);
        var (code, page) = (Path.Combine(folder.Path, "Late.cs"), Path.Combine(folder.Path, "Page.axaml"));
        File.WriteAllText(code, "");
        File.WriteAllText(page, "");
        Assert.Equal(1, await Compiles());
        Assert.Equal(1, await Compiles());

        var expected = 1;
        foreach (var file in (string[])[code, page])
        {
            var assembly = Path.Combine(folder.Path, "Late.dll");
            File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(Path.Combine(folder.Path, "site.json.compiling")).AddSeconds(1));
            File.SetLastWriteTimeUtc(assembly, File.GetLastWriteTimeUtc(file).AddSeconds(1));
            Assert.Equal(++expected, await Compiles());
        }

        async Task<int> Compiles()
        {
            using var process = Process.Start(new ProcessStartInfo("dotnet", ["msbuild", project, "-t:CoreCompile", "-nologo", "-v:q"]) { RedirectStandardOutput = true })!;
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.True(process.ExitCode == 0, output);
            return File.ReadLines(Path.Combine(folder.Path, "compiles.txt")).Count();
        }
    }

    // The development server looks at the sources of each project the page is built from.
    [Fact]
    public void ASiteNamesTheSourcesOfTheProjectsItReferences()
    {
        var targets = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "NetWasm.Sdk", "Sdk", "NetWasm.Toolchain.targets")).Root!;
        var told = Assert.Single(targets.Descendants(), static element => element.Name.LocalName == "NetWasmCompileNote");
        Assert.Equal(("$(NetWasmSiteMap).compiling", "TargetPathWithTargetPlatformMoniker"), (told.Value, told.Parent!.Name.LocalName));
        Assert.Equal(["$(NetWasmSiteMap).compiling", "@(_ResolvedProjectReferencePaths->'%(NetWasmCompileNote)')"],
            targets.Descendants().Where(static element => element.Name.LocalName == "_NetWasmSiteCompileNote").Select(static element => (string?)element.Attribute("Include")).OfType<string>());
        Assert.Equal("@(_NetWasmSiteCompileNote)", Assert.Single(targets.Descendants(), static element => (string?)element.Attribute("File") == "$(NetWasmSiteMap).compiled").Attribute("Lines")!.Value);
    }

    // A module under dotnet watch may lack the last edits. The server that holds its requests is found before the compiler is
    // told so, and nothing leaves the machine from it.
    [Fact]
    public void AModuleThatLacksEditsIsNeitherPublishedNorPacked()
    {
        var targets = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "NetWasm.Sdk", "Sdk", "NetWasm.Toolchain.targets")).Root!;
        XElement Find(string name) => Assert.Single(targets.Elements(), element => (string?)element.Attribute("Name") == name);

        var require = Find("_NetWasmRequireWholeModule");
        Assert.Equal("PrepareForPublish;GenerateNuspec", (string?)require.Attribute("BeforeTargets"));
        var error = Assert.Single(require.Elements());
        Assert.Equal("Exists('$(NetWasmOutputPath).load.wasm')", (string?)error.Attribute("Condition"));
        Assert.Contains("Run dotnet build first", (string?)error.Attribute("Text"), StringComparison.Ordinal);

        var find = Find("_NetWasmFindLoadPatchServer");
        Assert.Equal("_NetWasmDecideLoadPatch", (string?)find.Attribute("BeforeTargets"));
        Assert.Contains("'$(_NetWasmPlacedWorker)' != 'true'", (string?)find.Attribute("Condition"), StringComparison.Ordinal);
    }

    // A compiler that a watched build left would write files beside a plain build, and back into a cleaned folder.
    [Theory]
    [InlineData("_NetWasmDecideLoadPatch", "'$(_NetWasmLoadedCompilerServer)' == '' AND ")]
    [InlineData("NetWasmCleanCompilerArtifacts", "")]
    public void ABuildEndsTheLoadedCompilerFirst(string target, string unless)
    {
        var first = NamedTarget(target).Elements().First();

        Assert.Equal("NetWasmEndLoadedCompilerTask", first.Name.LocalName);
        Assert.Equal(unless + "Exists('$(NetWasmIntermediateOutputPath)loaded-compiler.json')", (string?)first.Attribute("Condition"));
        Assert.Equal("$(NetWasmIntermediateOutputPath)loaded-compiler.json", (string?)first.Attribute("NotePath"));
    }

    // Its nwc is told, since another one may still have waited for the one that ended.
    [Fact]
    public void ABuildThatEndedALoadedCompilerSaysSo()
    {
        var output = Assert.Single(NamedTarget("_NetWasmDecideLoadPatch").Elements().First().Elements());
        var compile = Assert.Single(BuildFiles().SelectMany(static root => root.Descendants()), static element => element.Attribute("LoadedCompilerEnded") is not null);

        Assert.Equal(("Output", "Ended", "_NetWasmLoadedCompilerEnded"), (output.Name.LocalName, (string?)output.Attribute("TaskParameter"), (string?)output.Attribute("PropertyName")));
        Assert.Equal("$(_NetWasmLoadedCompilerEnded)", (string?)compile.Attribute("LoadedCompilerEnded"));
    }

    private static XElement NamedTarget(string name) =>
        Assert.Single(BuildFiles().SelectMany(static root => root.Elements()), element => (string?)element.Attribute("Name") == name);

    // On every system unless it is turned off, and only where a development server's file says when it has to end. A build that writes diagnostics has none.
    [Fact]
    public void ALoadedCompilerNeedsAWatchedPage()
    {
        var server = NamedTarget("_NetWasmFindLoadPatchServer").Descendants().Single(static element => element.Name.LocalName == "_NetWasmLoadedCompilerServer");

        Assert.Equal("$(NetWasmSiteMap).server.json", server.Value);
        Assert.Equal("'$(NetWasmLoadedCompiler)' != 'false' AND '$(NetWasmHotReload)' == 'true' AND '$(_NetWasmHotReloadSite)' == 'true' AND '$(_NetWasmRunServesBrowser)' == 'true'" +
            " AND '$(NetWasmDiagnosticTracePath)' == '' AND '$(NetWasmDiagnosticLogPath)' == ''",
            (string?)server.Parent!.Attribute("Condition"));
    }

    // Whatever else reaches the app is a library, whose code no edit replaces: also one of the solution that is referenced as a file or
    // comes in a package. MSBuild marks the first ResolveAssemblyReference and the second not at all.
    [Fact]
    public void OnlyTheAppAndWhatItReferencesAsProjectsTakeEdits()
    {
        var included = BuildFiles().SelectMany(static root => root.Descendants())
            .Where(static element => element.Name.LocalName == "_NetWasmHotReloadAssembly" && element.Attribute("Include") is not null)
            .Select(static element => ((string?)element.Attribute("Include"), (string?)element.Attribute("Condition"))).ToArray();

        Assert.Equal([("$(AssemblyName)", null),
            ("@(_NetWasmManagedLinkReference->'%(Filename)')", "'%(_NetWasmManagedLinkReference.ReferenceSourceTarget)' == 'ProjectReference'")], included);
    }

    // An archive decides what the calls into it are compiled for, so a build after its change alone compiles again.
    [Fact]
    public void ANativeLibraryThatChangesCompilesAgain()
    {
        var compiles = BuildFiles().SelectMany(static root => root.Descendants())
            .Where(static element => element.Name.LocalName == "NetWasmCompileTask" && element.Attribute("NativeLibraries") is not null)
            .Select(static element => (string?)element.Parent!.Attribute("Inputs")).ToArray();

        Assert.Equal(2, compiles.Length);
        Assert.All(compiles, static inputs => Assert.Contains("@(NativeLibrary)", inputs, StringComparison.Ordinal));
    }

    private static XElement[] BuildFiles() =>
        [.. Directory.EnumerateFiles(Path.Combine(FindRepositoryRoot(), "src"), "*", SearchOption.AllDirectories)
            .Where(static path => path.EndsWith(".targets", StringComparison.Ordinal) ||
                path.EndsWith(".props", StringComparison.Ordinal))
            .Where(static path => !path.Split(Path.DirectorySeparatorChar).Any(static part => part is "bin" or "obj"))
            .Select(static path => XDocument.Load(path).Root!)];

    // The targets a DependsOnTargets list names, with the lists the properties it names hold.
    private static IEnumerable<string> TargetNames(string list, ILookup<string, string> properties, int depth = 0)
    {
        foreach (var entry in list.Split([';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var property = Regex.Match(entry, @"^\$\((\w+)\)$");
            if (!property.Success)
            {
                yield return entry;
            }
            else if (depth < 4)
            {
                foreach (var name in properties[property.Groups[1].Value].SelectMany(value => TargetNames(value, properties, depth + 1)))
                {
                    yield return name;
                }
            }
        }
    }

    // The items and properties a target declares, directly or as a task's output.
    private static IEnumerable<string> Produces(XElement target) =>
        target.Descendants()
            .Where(static element => element.Name.LocalName is "ItemGroup" or "PropertyGroup")
            .SelectMany(static group => group.Elements())
            .Select(static declared => declared.Name.LocalName)
            .Concat(target.Descendants()
                .Where(static element => element.Name.LocalName == "Output")
                .Select(static output => (string?)output.Attribute("ItemName") ?? (string?)output.Attribute("PropertyName"))
                .OfType<string>());
}
