// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NetWasm.Sdk.Pack.Tests;

// Visual Studio evaluates and builds with MSBuild on .NET Framework, from a folder of its own. These read every build
// file the packages ship for what works only in the dotnet command.
public sealed partial class VisualStudioBuildFileTests
{
    // Property functions that .NET Framework 4.7.2 has and MSBuild allows. Look a new one up in both before adding it:
    // Path.IsPathFullyQualified and Path.GetRelativePath, for example, exist only in .NET.
    private static readonly HashSet<string> Functions =
    [
        "MSBuild::EnsureTrailingSlash", "MSBuild::Escape", "MSBuild::GetTargetFrameworkIdentifier",
        "MSBuild::GetTargetFrameworkVersion", "MSBuild::IsOSPlatform", "MSBuild::MakeRelative", "MSBuild::NormalizeDirectory",
        "MSBuild::NormalizePath", "MSBuild::Unescape", "MSBuild::ValueOrDefault", "MSBuild::VersionGreaterThanOrEquals",
        "System.DateTime::UtcNow", "System.Environment::GetEnvironmentVariable", "System.Environment::GetFolderPath", "System.IO.Directory::Exists",
        "System.IO.File::ReadAllText", "System.IO.Path::ChangeExtension", "System.IO.Path::Combine",
        "System.IO.Path::DirectorySeparatorChar", "System.IO.Path::GetDirectoryName", "System.IO.Path::GetFileName",
        "System.IO.Path::GetFileNameWithoutExtension", "System.IO.Path::GetFullPath", "System.IO.Path::IsPathRooted",
        "System.Runtime.InteropServices.RuntimeInformation::OSArchitecture", "System.String::CompareOrdinal", "System.String::Copy", "System.String::Equals",
        "System.Text.RegularExpressions.Regex::Escape", "System.Text.RegularExpressions.Regex::IsMatch",
        "System.Text.RegularExpressions.Regex::Match", "System.Text.RegularExpressions.Regex::Replace",
    ];

    private static readonly string[] PackageFolders = ["Sdk", "build", "buildTransitive", "content"];

    [Fact]
    public void PropertyFunctionsExistOnNetFramework() =>
        AssertNone((_, text) => StaticFunction().Matches(text).Select(match => $"{match.Groups[1]}::{match.Groups[2]}")
            .Where(function => !Functions.Contains(function)));

    // The .NET SDK is not in Visual Studio's MSBuild folder. NetWasm.Testing.VSTest names the test console there, for
    // dotnet test only: Visual Studio's MSBuild has no VSTest target. NetWasm.FastEdits gives its process that
    // folder for Avalonia's task, in a target that runs only under dotnet watch.
    [Fact]
    public void NothingIsImportedFromTheRunningMsBuildsFolder() =>
        AssertNone((name, text) => MsBuildFolder().Matches(text).Select(match => match.Value)
            .Where(property => name is not ("NetWasm.Testing.VSTest.targets" or "NetWasm.FastEdits.targets") || property != "$(MSBuildToolsPath)"));

    [Fact]
    public void EveryTaskNamesTheDotNetRuntimeAndNetWasmsTaskHostChoice() =>
        AssertNone((_, text) => XDocument.Parse(text).Descendants().Where(element => element.Name.LocalName == "UsingTask")
            .Where(task => (string?)task.Attribute("Runtime") != "NET" ||
                (string?)task.Attribute("TaskFactory") != "$(_NetWasmBuildTaskFactory)" || task.Attribute("AssemblyFile") is null)
            .Select(task => (string?)task.Attribute("TaskName") ?? "UsingTask"));

    private static void AssertNone(Func<string, string, IEnumerable<string>> find)
    {
        var files = BuildFiles().ToArray();
        Assert.Contains(files, file => Path.GetFileName(file) == "Sdk.targets");
        Assert.Empty(files.SelectMany(file => find(Path.GetFileName(file), File.ReadAllText(file))
            .Select(found => $"{Path.GetFileName(file)}: {found}")));
    }

    private static IEnumerable<string> BuildFiles()
    {
        var source = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(source!.FullName, "src/NetWasm.Sdk/Sdk/Sdk.props")))
        {
            source = source.Parent;
        }

        return Directory.EnumerateDirectories(Path.Combine(source.FullName, "src"))
            .SelectMany(project => PackageFolders.Select(folder => Path.Combine(project, folder)))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            .Where(file => Path.GetExtension(file) is ".props" or ".targets" or ".csproj");
    }

    [GeneratedRegex(@"\[([A-Za-z.]+)\]::([A-Za-z]+)")]
    private static partial Regex StaticFunction();

    [GeneratedRegex(@"\$\(MSBuild(SDKsPath|ToolsPath|BinPath|ExtensionsPath|ToolsRoot|FrameworkToolsPath)\w*\)")]
    private static partial Regex MsBuildFolder();
}
