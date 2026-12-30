// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.FastEdits.Projects;

namespace NetWasm.FastEdits.Tests.Projects;

/// <summary>In a folder two below the test's own. What is above that one is the machine's.</summary>
public sealed class SearchedFileFinderTests : IDisposable
{
    private readonly TestFolder _folder = new();
    private readonly SearchedFileFinder _finder = new();

    public void Dispose() => _folder.Dispose();

    private string At(string path) => Path.GetFullPath(Path.Combine(_folder.Root, path));

    private IEnumerable<string> Own(IEnumerable<string> files, string name) => files.Where(file => Path.GetFileName(file) == name && file.StartsWith(_folder.Root, StringComparison.Ordinal)).OrderBy(static file => file.Length).ThenBy(static file => file, StringComparer.Ordinal);

    [Theory]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    [InlineData("Directory.Build.rsp")]
    [InlineData("Directory.Packages.props")]
    [InlineData("global.json")]
    public void TheNearestOneIsTaken(string name)
    {
        Assert.Equal([At(name), At("a/" + name), At("a/b/" + name)], Own(_finder.FindForProject(At("a/b/My App.csproj")).Missing, name));
        // Above the test's folder too.
        Assert.Contains(_finder.FindForProject(At("a/b/My App.csproj")).Missing, file => Path.GetFileName(file) == name && !file.StartsWith(_folder.Root, StringComparison.Ordinal));
        _folder.Write(name, "");
        _folder.Write("a/" + name, "");

        var files = _finder.FindForProject(At("a/b/My App.csproj"));

        Assert.Equal([At("a/" + name)], files.Found.Where(file => Path.GetFileName(file) == name));
        Assert.Equal([At("a/b/" + name)], files.Missing.Where(file => Path.GetFileName(file) == name));
    }

    [Theory]
    [InlineData("nuget.config")]
    [InlineData("NuGet.config")]
    [InlineData("NuGet.Config")]
    public void NuGetTakesThoseOfAllFolders(string name)
    {
        _folder.Write("a/b/" + name, "");
        _folder.Write(name, "");

        var files = _finder.FindForProject(At("a/b/My App.csproj"));

        Assert.Equal([At(name), At("a/b/" + name)], Own(files.Found, name));
        Assert.Equal([At("a/" + name)], Own(files.Missing, name));
    }

    // As the documentation of MSBuild has it for one in each folder.
    [Fact]
    public void OneThatLooksForTheNextIsNotTheLast()
    {
        const string name = "Directory.Build.props";
        _folder.Write("a/b/" + name, "<Project><Import Project=\"$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))\" /></Project>");
        _folder.Write(name, "<Project />");

        var files = _finder.FindForProject(At("a/b/My App.csproj"));

        Assert.Equal([At(name), At("a/b/" + name)], Own(files.Found, name));
        Assert.Equal([At("a/" + name)], files.Missing.Where(static file => Path.GetFileName(file) == name));
    }

    [Theory]
    [InlineData("MSBuild.rsp")]
    [InlineData("packages.lock.json")]
    [InlineData("packages.My_App.lock.json")]
    public void SomeAreOnlyBesideTheProject(string name)
    {
        Assert.Equal([At("a/b/" + name)], _finder.FindForProject(At("a/b/My App.csproj")).Missing.Where(file => Path.GetFileName(file) == name));
        _folder.Write("a/b/" + name, "");

        Assert.Equal([At("a/b/" + name)], _finder.FindForProject(At("a/b/My App.csproj")).Found.Where(file => Path.GetFileName(file) == name));
    }

    [Fact]
    public void EachFolderWithAFileCounts()
    {
        _folder.Write("a/.globalconfig", "");

        var files = _finder.FindForSources([At("a/b/one.cs"), At("a/b/two.cs"), At("c/three.cs"), At("a/four.cs")]);

        Assert.Equal([At(".editorconfig"), At("a/.editorconfig"), At("c/.editorconfig"), At("a/b/.editorconfig")], Own(files.Missing, ".editorconfig"));
        Assert.Equal([At(".globalconfig"), At("c/.globalconfig"), At("a/b/.globalconfig")], Own(files.Missing, ".globalconfig"));
        Assert.Equal([At("a/.globalconfig")], files.Found);
        // One of these ends no search.
        Assert.Contains(At(".globalconfig"), _finder.FindForSources([At("a/b/one.cs")]).Missing);
        Assert.Empty(_finder.FindForSources([]).Missing);
    }

    [Theory]
    [InlineData("root = true", true)]
    [InlineData("# one\n  ROOT:True # two\n[*.cs]\n", true)]
    [InlineData("root = false\n", false)]
    [InlineData("[*.cs]\nroot = true\n", false)]
    [InlineData("my_root = true\nroot = trueish\n", false)]
    public void NothingAboveARootCounts(string text, bool isRoot)
    {
        _folder.Write("a/.editorconfig", text);
        _folder.Write(".editorconfig", "root = true");

        var files = _finder.FindForSources([At("a/b/one.cs")]);

        Assert.Equal(isRoot ? [At("a/.editorconfig")] : [At(".editorconfig"), At("a/.editorconfig")], files.Found);
        Assert.Equal([At("a/b/.editorconfig")], files.Missing.Where(static file => Path.GetFileName(file) == ".editorconfig"));
    }

    // Each of these changes what a build of the .NET SDK makes.
    [Fact]
    public void ABuildLooksForThem()
    {
        _folder.Write("a/b/App.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""");
        _folder.Write("a/b/one.cs", "");
        _folder.Write("a/Directory.Build.props", "<Project><PropertyGroup><DefineConstants>$(DefineConstants);PROPS</DefineConstants></PropertyGroup></Project>");
        _folder.Write("a/Directory.Build.targets", "<Project><PropertyGroup><DefineConstants>$(DefineConstants);TARGETS</DefineConstants></PropertyGroup></Project>");
        _folder.Write("a/Directory.Packages.props", "<Project><PropertyGroup><DefineConstants>$(DefineConstants);PACKAGES</DefineConstants></PropertyGroup></Project>");
        _folder.Write("a/Directory.Build.rsp", "-p:Response=RESPONSE");
        _folder.Write("a/b/MSBuild.rsp", "-p:Beside=BESIDE");
        _folder.Write("a/.editorconfig", "[*.cs]\n");
        _folder.Write(".globalconfig", "is_global = true\n");
        using var process = Process.Start(new ProcessStartInfo("dotnet", ["msbuild", "App.csproj", "-nologo", "-getProperty:DefineConstants", "-getProperty:Response", "-getProperty:Beside", "-getItem:EditorConfigFiles"])
        { WorkingDirectory = At("a/b"), RedirectStandardOutput = true })!;

        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0, output);
        Assert.All(["PROPS", "TARGETS", "PACKAGES", "RESPONSE", "BESIDE", At("a/.editorconfig"), At(".globalconfig")], expected => Assert.Contains(expected, output, StringComparison.Ordinal));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentException>("project", () => _finder.FindForProject(""));
        Assert.Throws<ArgumentNullException>("sources", () => _finder.FindForSources(null!));
    }
}
