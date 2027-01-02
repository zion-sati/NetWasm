// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using NetWasm.FastEdits.MsBuild;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.Integration;

// Which builds leave something for the edits after them, and which only end those before them.
public sealed class FastEditTargetsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-fast-edit-targets-").FullName;

    // The shell gives it the numbers of the processes.
    private string? _server;

    private string Edits => Path.Combine(_root, "obj", "netwasm", "fast-edit");

    private string Manifest => Path.Combine(_root, "obj", "manifest.json");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("", true)]
    [InlineData("NetWasmFastEdits=false", false)]
    [InlineData("NetWasmFastEdits=", true)]
    [InlineData("NetWasmFastEdits=auto", true)]
    [InlineData("NetWasmLoadedCompiler=false", false)]
    [InlineData("NetWasmLoadedCompiler=", true)]
    [InlineData("NetWasmHotReload=false", false)]
    [InlineData("_NetWasmBuildsModule=false", false)]
    [InlineData("Configuration=Release", false)]
    // dotnet watch would build for each C# file of such a project too.
    [InlineData("EnableDefaultItems=false", false)]
    [InlineData("_NetWasmMSBuildPath=/sdk/MSBuild.dll", false)]
    public async Task OnlyAWatchedDebugPageGetsEdits(string property, bool makes)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");

        var values = await RunAsync("-t:CoreCompile", property.Length == 0 ? "-p:Unused=1" : "-p:" + property);

        Assert.Equal(makes ? "true" : "false", values["_NetWasmMakesEdits"]);
        Assert.Equal(makes, values["_NetWasmEditBuild"].Length > 0);
        Assert.Equal(makes ? Path.Combine(Edits, "nwc.rsp") : "", values["_NetWasmEditArguments"]);
        // The C# compiler's step has the note among its outputs, or the first build that makes it would skip the step.
        Assert.Equal(makes ? Path.Combine(Edits, "csharp.json") : "", values["Outputs"]);
        Assert.Equal(makes ? "true" : "", values["ProvideCommandLineArgs"]);
        Assert.Equal(makes, Directory.Exists(Edits));
    }

    // An input that changes while the build runs, before or after the build has read it, is noted as it was before.
    [Fact]
    public async Task NotesEachInputBeforeTheBuildReadsIt()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        var old = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        foreach (var name in (string[])["page.html", "library.dll"])
        {
            await File.WriteAllTextAsync(Path.Combine(_root, name), "text", TestContext.Current.CancellationToken);
            File.SetLastWriteTimeUtc(Path.Combine(_root, name), old);
        }

        await RunAsync("-t:BeforeBuild;ChangePage;CoreCompile", "-p:Unused=1");

        using var note = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(Edits, "inputs.json"), TestContext.Current.CancellationToken));
        var files = note.RootElement.GetProperty("Files");
        // What the build finds on the way is noted before the C# compiler.
        foreach (var name in (string[])["page.html", "library.dll"])
        {
            var state = files.GetProperty(Path.Combine(_root, name)).GetProperty("State");
            Assert.Equal((4, old), (state.GetProperty("Size").GetInt64(), state.GetProperty("Written").GetDateTime()));
        }
        // Whatever file of the project is the newest.
        Assert.True(files.TryGetProperty(Path.Combine(_root, "Edits.proj"), out _));
        Assert.Equal("changed", (await File.ReadAllTextAsync(Path.Combine(_root, "page.html"), TestContext.Current.CancellationToken)).Trim());
    }

    // Avalonia rewrites the assembly inside the C# compiler's step. The process compares what the C# compiler writes, digit by digit.
    [Theory]
    [InlineData("")]
    [InlineData("CompileAvaloniaXaml")]
    public async Task NotesWhatTheCSharpCompilerWrote(string triggered)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        var assembly = Path.Combine(_root, "App.dll");
        await File.WriteAllTextAsync(assembly, "compiled", TestContext.Current.CancellationToken);

        await RunAsync("-t:CoreCompile", $"-p:TargetsTriggeredByCompilation={triggered}");

        using var note = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(Edits, "csharp.json"), TestContext.Current.CancellationToken));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData("compiled"u8)), note.RootElement.GetProperty("Output").GetString());
        Assert.Equal(triggered.Length == 0 ? "compiled" : "rewritten", (await File.ReadAllTextAsync(assembly, TestContext.Current.CancellationToken)).Trim());
    }

    // Each of these can come first, and finds edits that an earlier session left.
    [Theory]
    [InlineData("BeforeBuild")]
    [InlineData("PrepareForBuild")]
    [InlineData("CoreCompile")]
    public async Task ABuildWithoutEditsEndsThoseBeforeIt(string target)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        Directory.CreateDirectory(Path.Combine(Edits, new string('a', 32)));
        await File.WriteAllTextAsync(Path.Combine(Edits, "fast-edit.json"), "{}", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Manifest, "{}", TestContext.Current.CancellationToken);

        await RunAsync("-t:" + target, "-p:_NetWasmMSBuildPath=/sdk/MSBuild.dll");

        Assert.False(File.Exists(Path.Combine(Edits, "fast-edit.json")));
        Assert.False(Directory.Exists(Path.Combine(Edits, new string('a', 32))));
        // nwc's step runs, whatever the times of the sources say.
        Assert.False(File.Exists(Manifest));
    }

    // What a killed process and a copied project leave, which no build looks at. A rebuild makes edits of its own.
    [Theory]
    [InlineData("-t:CoreClean", "/sdk/MSBuild.dll", false)]
    [InlineData("-t:CoreClean;BeforeBuild;CoreCompile", "/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true)]
    public async Task ACleanLeavesNothingOfTheEdits(string targets, string tool, bool makes)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        Directory.CreateDirectory(Path.Combine(Edits, "xaml-1"));
        foreach (var name in (string[])["fast-edit.json", "inputs.json", "csharp.json", "nwc.rsp", "edit-process.memory", "edit.lock", "xaml-1/App.dll"])
            await File.WriteAllTextAsync(Path.Combine(Edits, name), "old", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Manifest, "{}", TestContext.Current.CancellationToken);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Edits, File.GetUnixFileMode(Edits) | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        await RunAsync(targets, "-p:_NetWasmMSBuildPath=" + tool);

        Assert.Equal(makes, Directory.Exists(Edits));
        if (makes) Assert.NotEqual("old", await File.ReadAllTextAsync(Path.Combine(Edits, "inputs.json"), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(Edits, "fast-edit.json")));
    }

    // An edit may still write until it is ended. The compiler's own clean comes before these targets, which are imported after it.
    [Fact]
    public async Task ACleanEndsTheEditsBeforeItDeletesAnything()
    {
        Directory.CreateDirectory(Path.Combine(Edits, new string('a', 32)));
        await File.WriteAllTextAsync(Path.Combine(Edits, "fast-edit.json"), "{}", TestContext.Current.CancellationToken);

        var values = await RunAsync("-t:Clean", "-p:_NetWasmMSBuildPath=/sdk/MSBuild.dll");

        Assert.Equal("ended", values["EditsAtClean"]);
        Assert.False(Directory.Exists(Edits));
    }

    // An editor's build may run at any time, also beside an edit.
    [Fact]
    public async Task ADesignTimeBuildLeavesThemAlone()
    {
        Directory.CreateDirectory(Edits);
        await File.WriteAllTextAsync(Path.Combine(Edits, "fast-edit.json"), "{}", TestContext.Current.CancellationToken);

        await RunAsync("-t:BeforeBuild;CoreCompile", "-p:DesignTimeBuild=true");

        Assert.True(File.Exists(Path.Combine(Edits, "fast-edit.json")));
    }

    // What dotnet watch loads after a build tells it which files to watch. The process of the test stands for the server.
    [Theory]
    [InlineData("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true, "$PPID", "true", "$$", "", "**/*.md;**/*.cs")]
    // After a build that failed it has to see the fix.
    [InlineData("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", false, "$PPID", "true", "$$", "a.cs;b.cs", "**/*.md")]
    // An editor's own.
    [InlineData("/sdk/MSBuild.dll", true, "$PPID", "true", "$$", "a.cs;b.cs", "**/*.md")]
    // The page has a server of its own, or only another project that is watched needs it. No session's server ever ran.
    [InlineData("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true, null, "true", "$$", "a.cs;b.cs", "**/*.md")]
    // The server has ended.
    [InlineData("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true, "2147483647", "true", "$$", "a.cs;b.cs", "**/*.md")]
    // It began without the edits.
    [InlineData("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true, "$PPID", "false", "$$", "a.cs;b.cs", "**/*.md")]
    // It is that of another dotnet watch.
    [InlineData("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true, "$PPID", "true", "$PPID", "a.cs;b.cs", "**/*.md")]
    public async Task DotnetWatchDoesNotWatchWhatItsServerDoes(string msbuild, bool isReady, string? server, string edits, string owner, string sources, string excluded)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        await LeaveAsync(isReady);
        if (server is not null) _server = $$"""{\"pid\":{{server}},\"loadPatches\":true,\"edits\":{{edits}},\"owner\":{{owner}}}""";

        var values = await RunAsync("-t:Compile;ListSources", "-p:DesignTimeBuild=true", "-p:_NetWasmMSBuildPath=" + msbuild);

        Assert.Equal((sources, excluded), (values["Sources"], values["DefaultItemExcludes"]));
    }

    [Fact]
    public async Task ABuildTakesEachSource()
    {
        await LeaveAsync(isReady: true);

        Assert.Equal("a.cs;b.cs", (await RunAsync("-t:Compile;ListSources", "-p:Unused=1"))["Sources"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheServerIsToldOfTheEditsThatABuildAllows(bool isReady)
    {
        await LeaveAsync(isReady);

        var given = (await RunAsync("-t:NetWasmSdkComputeRunArguments", "-p:DOTNET_HOST_PATH=/sdk/dotnet", "-p:RoslynTargetsPath=/sdk/Roslyn"))["_NetWasmRunEditArguments"];

        var (tasks, compiler) = (typeof(NetWasmEndEditsTask).Assembly.Location, Path.GetFullPath("/sdk/Roslyn/bincore/csc.runtimeconfig.json"));
        Assert.Equal(isReady ? $""" --edits "{Edits}" --editor "{tasks}" --compiler "{compiler}" --dotnet "/sdk/dotnet" """.TrimEnd() : "", given);
    }

    // The page asks the server for them after the first edit. It would load again and find no program.
    [Theory]
    [InlineData(true, true, "")]
    [InlineData(true, false, "browser/App.wasm.load.wasm")]
    [InlineData(false, false, "browser/App.wasm.patch.wasm;browser/App.wasm.load.wasm")]
    public async Task TheSiteHasThePatchesOfTheFirstEdit(bool hasPatch, bool hasLoadPatch, string expected)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        var module = Path.Combine(_root, "App.wasm");
        // The build lists its own.
        if (hasPatch) await File.WriteAllTextAsync(module + ".patch.wasm", "", TestContext.Current.CancellationToken);
        if (hasLoadPatch) await File.WriteAllTextAsync(module + ".load.wasm", "", TestContext.Current.CancellationToken);

        Assert.Equal(expected, (await RunAsync("-t:BeforeBuild;NetWasmSdkWriteSite", "-p:NetWasmOutputPath=" + module))["SitePaths"]);
        Assert.Equal("", (await RunAsync("-t:BeforeBuild;NetWasmSdkWriteSite", "-p:NetWasmOutputPath=" + module, "-p:NetWasmFastEdits=false"))["SitePaths"]);
        // The step itself takes them.
        Assert.Contains("""<_NetWasmSiteMapFile Include="@(_NetWasmEditSiteFile)" />""", await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "NetWasm.Toolchain.targets"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    // A reference stays an input wherever it lies: projects can share an output folder. Of the project's own items, those that the
    // build wrote there are none.
    [Fact]
    public async Task ReferencesAreNoItemsOfTheProject()
    {
        var targets = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "NetWasm.FastEdits.targets"), TestContext.Current.CancellationToken);
        HashSet<string> Named(string list) => [.. Regex.Matches(targets, $"<{list} Include=\"([^\"]*)\"").SelectMany(static match => Regex.Matches(match.Groups[1].Value, @"@\((\w+)\)")).Select(static match => match.Groups[1].Value)];
        var (inputs, items) = (Named("_NetWasmEditInput"), Named("_NetWasmEditItem"));

        foreach (var reference in (string[])["ReferencePathWithRefAssemblies", "ReferenceCopyLocalPaths", "_NetWasmFrameworkLinkReference", "Analyzer", "NativeLibrary"]) Assert.Contains(reference, inputs);
        Assert.Equal(["AdditionalFiles", "AvaloniaResource", "AvaloniaXaml", "EmbeddedResource"], items.Order());
        Assert.Equal(["Content", "None"], Named("_NetWasmEditContent").Order());
        Assert.Contains("Files=\"@(_NetWasmEditInput)\"\n                           Items=\"@(_NetWasmEditItem)\"", targets, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(targets, @"Files=""@\(_NetWasmEditInput\);@\(_NetWasmEditItem\);@\(_NetWasmEditContent\)"""));
    }

    // The .NET SDK takes them for content of this project, and each build of the library may write them again.
    [Fact]
    public async Task WhatTheBuildsOfALibraryBelowTheProjectWriteIsNoInput()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        await File.WriteAllTextAsync(Path.Combine(_root, "App.dll"), "assembly", TestContext.Current.CancellationToken);

        var values = await RunAsync("-t:BeforeBuild;CoreCompile;NetWasmSdkWriteSite;ListItems", "-p:_NetWasmHotReloadSite=true", "-p:_NetWasmLoadedCompilerServer=server.json", "-p:_NetWasmEditArgumentsFailure=none");

        Assert.Equal(["Lib/bin/schema.json", Path.Combine(_root, "Lib", "data.txt")], values["Items"].Split(';').Distinct());
    }

    // A folder where a file has to go stands for a full disk.
    [Theory]
    [InlineData("inputs.json.new", "")]
    [InlineData("csharp.json.new", "")]
    [InlineData("other", "disk full")]
    public async Task ABuildThatCannotLeaveANoteSaysSoAndGoesOn(string folder, string nwcFailure)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "No build makes edits there yet.");
        Directory.CreateDirectory(Path.Combine(Edits, folder));
        var log = Path.Combine(_root, "build.log");
        await File.WriteAllTextAsync(Path.Combine(_root, "App.dll"), "assembly", TestContext.Current.CancellationToken);

        await RunAsync("-t:BeforeBuild;CoreCompile;NetWasmSdkWriteSite", "-p:_NetWasmHotReloadSite=true", "-p:_NetWasmLoadedCompilerServer=server.json", "-p:_NetWasmEditArgumentsFailure=" + nwcFailure, $"-flp:logfile={log};verbosity=minimal");

        var said = Assert.Single(await File.ReadAllLinesAsync(log, TestContext.Current.CancellationToken), static line => line.Contains("NetWasm: ", StringComparison.Ordinal));
        Assert.Contains("The next edits of C# need whole builds: ", said, StringComparison.Ordinal);
        Assert.Contains(nwcFailure.Length > 0 ? nwcFailure : Path.Combine(Edits, folder), said, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Edits, "fast-edit.json")));
        Assert.Contains("""<Output TaskParameter="EditArgumentsFailure" PropertyName="_NetWasmEditArgumentsFailure" />""",
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "NetWasm.Compiler.Tasks.targets"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    private async Task LeaveAsync(bool isReady)
    {
        Directory.CreateDirectory(Edits);
        if (isReady) await File.WriteAllTextAsync(Path.Combine(Edits, "fast-edit.json"), "{}", TestContext.Current.CancellationToken);
    }

    private async Task<Dictionary<string, string>> RunAsync(params string[] arguments)
    {
        var assets = Path.Combine(AppContext.BaseDirectory, "IntegrationAssets");
        File.Copy(Path.Combine(assets, "global.json"), Path.Combine(_root, "global.json"), overwrite: true);
        await File.WriteAllTextAsync(Path.Combine(_root, "Edits.proj"), """
            <Project>
              <PropertyGroup>
                <TargetFramework>netwasm0.1</TargetFramework>
                <NetWasmGuestFramework>true</NetWasmGuestFramework>
                <Configuration>Debug</Configuration>
                <BaseIntermediateOutputPath>obj/</BaseIntermediateOutputPath>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <DefaultItemExcludes>**/*.md</DefaultItemExcludes>
                <NetWasmFastEdits>true</NetWasmFastEdits>
                <OutDir>bin/</OutDir>
                <NetWasmLoadedCompiler>true</NetWasmLoadedCompiler>
                <NetWasmHotReload>true</NetWasmHotReload>
                <_NetWasmBuildsModule>true</_NetWasmBuildsModule>
                <_NetWasmSiteBrowserPath>browser/</_NetWasmSiteBrowserPath>
                <_NetWasmMSBuildPath>/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll</_NetWasmMSBuildPath>
                <NetWasmSiteMap>$(MSBuildThisFileDirectory)obj/site.json</NetWasmSiteMap>
                <NetWasmArtifactManifestPath>$(MSBuildThisFileDirectory)obj/manifest.json</NetWasmArtifactManifestPath>
                <RoslynTargetsPath>/sdk/Roslyn</RoslynTargetsPath>
                <DOTNET_HOST_PATH>/sdk/dotnet</DOTNET_HOST_PATH>
                <NetWasmCompilerPath>/sdk/nwc</NetWasmCompilerPath>
                <NetWasmCoreModuleOutputPath>obj/App.core.wasm</NetWasmCoreModuleOutputPath>
                <NetWasmInteropManifestPath>obj/interop.json</NetWasmInteropManifestPath>
                <NetWasmCompilerMetadataPath>obj/metadata.json</NetWasmCompilerMetadataPath>
                <NetWasmOutputPath>App.wasm</NetWasmOutputPath>
                <_NetWasmStartupPath>obj/startup.json</_NetWasmStartupPath>
                <_NetWasmHotReloadRecord>obj/record.json</_NetWasmHotReloadRecord>
                <_NetWasmHotReloadRecordSitePath>browser/record.json</_NetWasmHotReloadRecordSitePath>
              </PropertyGroup>
              <Target Name="NetWasmCleanCompilerArtifacts" BeforeTargets="CoreClean">
                <PropertyGroup>
                  <EditsAtClean>ended</EditsAtClean>
                  <EditsAtClean Condition="Exists('obj/netwasm/fast-edit/fast-edit.json')">not ended</EditsAtClean>
                </PropertyGroup>
              </Target>
              <Import Project="$(EditTargets)" />
              <UsingTask TaskName="NetWasm.Hosting.Build.MsBuild.NetWasmFindWrittenFilesTask" AssemblyFile="$(HostingBuildTasks)" />
              <ItemGroup>
                <None Include="page.html" Condition="Exists('page.html')" />
                <None Include="Lib/data.txt;Lib/bin/built.txt;Lib/obj/built.txt" Condition="'$(_NetWasmEditArgumentsFailure)' == 'none'" />
                <AdditionalFiles Include="Lib/bin/schema.json" Condition="'$(_NetWasmEditArgumentsFailure)' == 'none'" />
                <_ResolvedProjectReferencePaths Include="Lib/bin/Lib.dll" MSBuildSourceProjectFile="$(MSBuildThisFileDirectory)Lib/Lib.csproj" />
                <IntermediateAssembly Include="App.dll" />
                <Compile Include="a.cs;b.cs" />
              </ItemGroup>
              <Target Name="BeforeBuild" />
              <Target Name="ChangePage">
                <WriteLinesToFile File="page.html" Lines="changed" Overwrite="true" />
                <ItemGroup>
                  <ReferencePathWithRefAssemblies Include="library.dll" />
                </ItemGroup>
              </Target>
              <Target Name="PrepareForBuild" />
              <Target Name="Compile" />
              <Target Name="NetWasmSdkComputeRunArguments" />
              <Target Name="ListSources">
                <PropertyGroup>
                  <Sources>@(Compile)</Sources>
                </PropertyGroup>
              </Target>
              <Target Name="ListItems">
                <PropertyGroup>
                  <Items>@(_NetWasmEditItem)</Items>
                </PropertyGroup>
              </Target>
              <Target Name="Clean" DependsOnTargets="BeforeClean;CoreClean" />
              <Target Name="BeforeClean" />
              <Target Name="CoreClean" />
              <Target Name="NetWasmSdkWriteSite">
                <PropertyGroup>
                  <SitePaths>@(_NetWasmEditSiteFile->'%(RelativePath)')</SitePaths>
                </PropertyGroup>
              </Target>
              <Target Name="CoreCompile">
                <PropertyGroup>
                  <Outputs>@(CustomAdditionalCompileOutputs)</Outputs>
                </PropertyGroup>
                <ItemGroup>
                  <CscCommandLineArgs Include="/out:App.dll" />
                </ItemGroup>
                <CallTarget Targets="$(TargetsTriggeredByCompilation)" Condition="'$(TargetsTriggeredByCompilation)' != ''" />
              </Target>
              <Target Name="CompileAvaloniaXaml">
                <WriteLinesToFile File="App.dll" Lines="rewritten" Overwrite="true" />
              </Target>
            </Project>
            """, TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo(_server is null ? "dotnet" : "/bin/sh") { WorkingDirectory = _root, UseShellExecute = false, RedirectStandardOutput = true };
        // MSBuild gets the number of the shell, which it takes the place of.
        if (_server is not null) foreach (var argument in (string[])["-c", $"echo \"{_server}\" > obj/site.json.server.json; exec dotnet \"$@\"", "sh"]) start.ArgumentList.Add(argument);
        foreach (var argument in (string[])
        [
            "msbuild", "Edits.proj", "-nologo", "-v:q", "-p:EditTargets=" + Path.Combine(assets, "NetWasm.FastEdits.targets"),
            "-p:_NetWasmFastEditTasks=" + typeof(NetWasmEndEditsTask).Assembly.Location, "-p:HostingBuildTasks=" + typeof(NetWasmFindWrittenFilesTask).Assembly.Location,
            "-getProperty:_NetWasmMakesEdits,_NetWasmEditBuild,_NetWasmEditArguments,ProvideCommandLineArgs,Outputs,Sources,DefaultItemExcludes,SitePaths,Items,_NetWasmRunEditArguments,EditsAtClean", .. arguments,
        ]) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, output);
        return JsonElement.Parse(output).GetProperty("Properties").EnumerateObject().ToDictionary(static property => property.Name, static property => property.Value.GetString()!);
    }
}
