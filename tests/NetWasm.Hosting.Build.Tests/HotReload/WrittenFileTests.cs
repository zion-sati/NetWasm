// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.MsBuild;
using Task = System.Threading.Tasks.Task;

namespace NetWasm.Hosting.Build.Tests.HotReload;

// The development server watches the files that people write, and dotnet watch does not. A save of one that is missing is lost.
public sealed class WrittenFileTests : IDisposable
{
    // As someone's own folder for programs, or one that is named after a language's object files.
    private readonly string _root = Path.Combine(Directory.CreateTempSubdirectory("written-").FullName, "bin", "obj", "App");

    public WrittenFileTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(Path.GetFullPath("../../..", _root), recursive: true);

    private string At(string path) => Path.GetFullPath(path, _root);

    [Theory]
    [InlineData("obj/;bin/", "bin/x.cs;obj/Debug/info.cs", "a.cs;Models/bin/b.cs;Models/obj/c.cs;robin/d.cs;../Shared/e.cs;../bin.cs")]
    // As a project names them that was written on Windows, without an end or with dots, or not at all.
    [InlineData("""obj\;out\bin;;./gen/../tmp""", "obj/info.cs;out/bin/x.cs;tmp/y.cs", "out/a.cs;out/binary/b.cs;gen/c.cs;bin/d.cs")]
    // With one folder for all output, of which the project's own is a part.
    [InlineData("../artifacts/obj/App/;../artifacts/", "../artifacts/obj/App/info.cs;../artifacts/gen/x.cs", "a.cs;bin/b.cs")]
    // Into the project's own folder, or one above it: all sources are there.
    [InlineData("./;../;obj/", "obj/info.cs", "a.cs;build/b.cs;../e.cs")]
    // Of nobody this build knows. There the names are all there is.
    [InlineData("obj/", "../Tool/bin/Debug/x.cs;../obj/y.cs", "../Tool/binary/a.cs;../Tool/b.cs")]
    public void LeavesOutWhatTheProjectsBuildsWrite(string output, string made, string written)
    {
        var expected = written.Split(';').Select(At).ToArray();

        Assert.Equal(expected, Finder(StringComparison.Ordinal).Find([.. made.Split(';').Select(At), .. expected], [new(_root, output.Split(';'))]));
    }

    [Fact]
    public void AReferencedProjectHasItsOwnFolders()
    {
        ProjectFolders[] projects = [new(_root, ["obj/"]), new(At("../Library"), ["build/", "/nowhere"])];
        string[] written = [At("../Library/a.cs"), At("../Library/bin/b.cs")];

        Assert.Equal(written, Finder(StringComparison.Ordinal).Find([.. written, At("../Library/build/x.cs")], projects));
    }

    [Theory]
    [InlineData(StringComparison.Ordinal, true)]
    [InlineData(StringComparison.OrdinalIgnoreCase, false)]
    public void NamesAreComparedAsTheSystemDoes(StringComparison paths, bool isAnother)
    {
        string[] files = [At("OBJ/x.cs"), At("../Tool/Bin/y.cs")];

        Assert.Equal(isAnother ? files : [], Finder(paths).Find(files, [new(_root, ["obj/"])]));
        Assert.Equal(OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase, WrittenFileFinder.OfThisSystem);
    }

    [Fact]
    public void TheTaskTakesTheFoldersOfReferencesThatHaveThem()
    {
        var task = new NetWasmFindWrittenFilesTask
        {
            ProjectDirectory = _root,
            Output = "obj/;bin/",
            Files = [new TaskItem(At("a.cs")), new TaskItem(At("obj/x.cs")), new TaskItem(At("../Library/bin/b.cs")), new TaskItem(At("../Library/build/x.cs")), new TaskItem(At("../Other/bin/x.cs"))],
            References = [Reference("Library.dll", At("../Library"), "build/"), new TaskItem("Other.dll")],
        };

        Assert.True(task.Execute());

        Assert.Equal([At("a.cs"), At("../Library/bin/b.cs")], task.Written.Select(static file => file.ItemSpec));
    }

    // Such as one for the .NET that the app and a tool both use, in a folder of the app.
    [Theory]
    [InlineData("Lib/bin/Debug/Lib.dll", "Lib/bin/Debug/built.txt;Lib/obj/x.cs", "Lib/data.txt;bin.txt")]
    [InlineData("Lib/out/Lib.dll", "Lib/out/built.txt;Lib/bin/x.cs", "Lib/data.txt")]
    // Into its own folder.
    [InlineData("Lib/Lib.dll", "Lib/bin/x.cs", "Lib/data.txt")]
    public void AReferenceThatNetWasmDoesNotBuildHasTheUsualFoldersAndThatOfItsAssembly(string assembly, string made, string written)
    {
        var reference = new TaskItem(At(assembly));
        reference.SetMetadata("MSBuildSourceProjectFile", At("Lib/Lib.csproj"));
        var expected = written.Split(';').Select(At).ToArray();
        var task = new NetWasmFindWrittenFilesTask { ProjectDirectory = _root, Output = "obj/;bin/", Files = [.. made.Split(';').Select(At).Concat(expected).Select(static file => new TaskItem(file))], References = [reference] };

        Assert.True(task.Execute());

        Assert.Equal(expected, task.Written.Select(static file => file.ItemSpec));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("files", static () => new NetWasmFindWrittenFilesTask(null!));
        Assert.Throws<ArgumentNullException>("files", static () => Finder(StringComparison.Ordinal).Find(null!, []));
        Assert.Throws<ArgumentNullException>("projects", static () => Finder(StringComparison.Ordinal).Find([], null!));
    }

    // The SDK's step before the C# compiler, in a project below folders with the names of output.
    [Fact]
    public async Task TheListOfABuildHasTheSourcesOfTheProject()
    {
        // MSBuild reads %25 as the percent sign that the file's name has.
        Compile("a%2541.cs;Models/bin/b.cs;../Shared/c.cs;obj/Debug/info.cs;out/x.cs", "<BaseIntermediateOutputPath>obj/</BaseIntermediateOutputPath><OutputPath>out/</OutputPath>");

        await Build();

        Assert.Equal([At("a%41.cs"), At("Models/bin/b.cs"), At("../Shared/c.cs")], File.ReadLines(At("site.json.compiling")));
    }

    // A file saved while the C# compiler runs is older than the assembly that lacks it, so MSBuild sees nothing to compile.
    [Fact]
    public async Task AFileSavedDuringACompileIsCompiledByTheNextBuild()
    {
        Compile("*.cs", "");
        var (code, page) = (At("Late.cs"), At("Page.axaml"));
        File.WriteAllText(code, "");
        File.WriteAllText(page, "");
        Assert.Equal(1, await Compiles());
        Assert.Equal(1, await Compiles());

        var expected = 1;
        foreach (var file in (string[])[code, page])
        {
            File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(At("site.json.compiling")).AddSeconds(1));
            File.SetLastWriteTimeUtc(At("Late.dll"), File.GetLastWriteTimeUtc(file).AddSeconds(1));
            Assert.Equal(++expected, await Compiles());
        }

        async Task<int> Compiles()
        {
            await Build();
            return File.ReadLines(At("compiles.txt")).Count();
        }
    }

    private static WrittenFileFinder Finder(StringComparison paths) => new(paths);

    private static TaskItem Reference(string name, string folder, string output)
    {
        var item = new TaskItem(name);
        item.SetMetadata("NetWasmProjectFolder", folder);
        item.SetMetadata("NetWasmProjectOutput", output);
        return item;
    }

    private void Compile(string sources, string properties)
    {
        var targets = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "NetWasm.Sdk", "Sdk", "NetWasm.Toolchain.targets")).Root!;
        var note = Assert.Single(targets.Elements(), static element => (string?)element.Attribute("Name") == "_NetWasmNoteCompile");
        File.WriteAllText(At("Late.proj"), $"""
            <Project>
              <UsingTask TaskName="{typeof(NetWasmFindWrittenFilesTask).FullName}" AssemblyFile="{typeof(NetWasmFindWrittenFilesTask).Assembly.Location}" />
              <PropertyGroup><_NetWasmWatched>true</_NetWasmWatched><NetWasmGuestFramework>true</NetWasmGuestFramework><NetWasmSiteMap>$(MSBuildProjectDirectory)/site.json</NetWasmSiteMap>{properties}</PropertyGroup>
              <ItemGroup><Compile Include="{sources}" /><AdditionalFiles Include="*.axaml" /><IntermediateAssembly Include="Late.dll" /></ItemGroup>
              {Regex.Replace(note.ToString(), " xmlns=\"[^\"]*\"", "")}
              <Target Name="CoreCompile" Inputs="@(Compile);@(AdditionalFiles)" Outputs="@(IntermediateAssembly)">
                <WriteLinesToFile File="compiles.txt" Lines="one" />
                <Touch Files="@(IntermediateAssembly)" AlwaysCreate="true" />
              </Target>
            </Project>
            """);
    }

    private async Task Build()
    {
        using var process = Process.Start(new ProcessStartInfo("dotnet", ["msbuild", At("Late.proj"), "-t:CoreCompile", "-nologo", "-v:q", "-nodeReuse:false"]) { RedirectStandardOutput = true })!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, output);
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "NetWasm.slnx"))) folder = folder.Parent!;
        return folder.FullName;
    }
}
