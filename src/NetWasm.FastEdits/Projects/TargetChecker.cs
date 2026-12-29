// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;

namespace NetWasm.FastEdits.Projects;

/// <summary>
/// An edit runs no target. That is wrong for one that makes something of the C# files before nwc's step. Those of the SDK, NetWasm
/// and Avalonia are known. One of a package must name neither the C# files nor the assembly that the C# compiler made of them: a tool
/// that rewrites it may have found nothing to do in the last build. One of the user's own must neither use the C# files, through
/// whatever other items and properties, nor run a program or a task that is not known.
/// </summary>
internal sealed partial class TargetChecker : ITargetChecker
{
    private static readonly FrozenSet<string> KnownTasks = FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "PropertyGroup", "ItemGroup", "Copy", "WriteLinesToFile", "MakeDir", "Message", "Warning", "Error",
        "Delete", "RemoveDir", "Touch", "ReadLinesFromFile", "ConvertToAbsolutePath", "RemoveDuplicates", "AssignTargetPath", "CreateItem", "CreateProperty", "Move", "XmlPeek", "ZipDirectory", "Unzip", "OnError");

    // They run after nwc's step, or in no build.
    private static readonly FrozenSet<string> LateTargets = FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "Build", "AfterBuild", "PostBuildEvent", "Rebuild", "AfterRebuild", "Publish", "AfterPublish",
        "PrepareForPublish", "ComputeFilesToPublish", "CopyFilesToPublishDirectory", "Pack", "_GetPackageFiles", "GenerateNuspec", "Clean", "BeforeClean", "CoreClean", "AfterClean", "Test", "VSTest", "Run");

    // That of native AOT compiles no page.
    private static readonly string[] KnownPackages = ["netwasm.", "avalonia", "microsoft.net.", "microsoft.dotnet.ilcompiler"];

    public string? Find(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var own = project.Targets.Values.Where(target => IsOwn(project, target.FullPath)).Select(static target => (Target: target, Element: Read(target))).ToList();
        var names = Users(project, own.Select(static target => target.Element));
        foreach (var (target, element) in own.Where(target => IsEarly(project, target.Target)))
        {
            if (Uses(element, names)) return $"The target {target.Name} in {target.FullPath} uses C# files.";
            if (element.Elements().FirstOrDefault(static task => !KnownTasks.Contains(task.Name.LocalName)) is { } task) return $"The target {target.Name} in {target.FullPath} runs {task.Name.LocalName}.";
        }
        foreach (var target in project.Targets.Values.Where(target => IsUnknownPackage(project, target.FullPath) && IsEarly(project, target)))
        {
            var element = Read(target);
            if (Uses(element, ["@(Compile"])) return $"The target {target.Name} in {target.FullPath} uses C# files.";
            if (Uses(element, ["@(IntermediateAssembly"])) return $"The target {target.Name} in {target.FullPath} uses the program's assembly.";
        }
        return null;
    }

    private static bool IsOwn(Project project, string file) => !IsIn(file, project.GetPropertyValue("NetCoreRoot")) && !IsPackage(project, file) && !IsIn(file, Obj(project));

    private static bool IsPackage(Project project, string file) => IsIn(file, project.GetPropertyValue("NuGetPackageRoot"));

    private static bool IsUnknownPackage(Project project, string file) => IsPackage(project, file) &&
        !KnownPackages.Any(name => Path.GetRelativePath(project.GetPropertyValue("NuGetPackageRoot"), file).StartsWith(name, StringComparison.OrdinalIgnoreCase));

    private static string Obj(Project project) => project.GetPropertyValue("MSBuildProjectExtensionsPath");

    private static bool IsIn(string file, string folder) => folder.Length > 0 && file.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    // A target runs with the first that brings it: one that it hooks into, or one that names it. Without either it never runs.
    private static bool IsEarly(Project project, ProjectTargetInstance target) =>
        Names(target.BeforeTargets).Concat(Names(target.AfterTargets)).Any(static hook => !LateTargets.Contains(hook)) || !LateTargets.Contains(target.Name) && IsNamed(project, target.Name);

    private static bool IsNamed(Project project, string name) =>
        project.Targets.Values.Any(target => Names(project.ExpandString(target.DependsOnTargets)).Contains(name, StringComparer.OrdinalIgnoreCase)) ||
        project.AllEvaluatedProperties.Any(property => property.Name.EndsWith("DependsOn", StringComparison.OrdinalIgnoreCase) && Names(property.EvaluatedValue).Contains(name, StringComparer.OrdinalIgnoreCase)) ||
        project.Imports.Select(static import => import.ImportedProject).Append(project.Xml).Any(file => Names(project.ExpandString(file.InitialTargets)).Contains(name, StringComparer.OrdinalIgnoreCase));

    private static string[] Names(string list) => list.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static XElement Read(ProjectTargetInstance target) =>
        XDocument.Load(target.FullPath, LoadOptions.SetLineInfo).Descendants().FirstOrDefault(element =>
            element.Name.LocalName == "Target" && ((IXmlLineInfo)element).LineNumber == target.Location.Line && ProjectCollection.Unescape(element.Attribute("Name")?.Value) == target.Name)
            ?? throw new IOException($"{target.FullPath} changed during the build.");

    // How a target names C# files: by items and properties that have some, and by those that a target of the user makes of these.
    private static HashSet<string> Users(Project project, IEnumerable<XElement> targets)
    {
        var names = project.AllEvaluatedItems.Where(static item => item.EvaluatedInclude.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Select(static item => "@(" + item.ItemType)
            .Concat(project.AllEvaluatedProperties.Where(property => property.Xml is { } xml && IsOwn(project, xml.ContainingProject.FullPath) && HasCSharp(property.EvaluatedValue)).Select(static property => "$(" + property.Name))
            .Append("@(Compile").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var all = targets.ToList();
        int count;
        do
        {
            count = names.Count;
            names.UnionWith(all.Where(target => Uses(target, names)).SelectMany(Makes));
        }
        while (names.Count != count);
        return names;
    }

    private static IEnumerable<string> Makes(XElement target) => target.Elements().SelectMany(static group => group.Name.LocalName switch
    {
        "ItemGroup" => group.Elements().Select(static item => "@(" + item.Name.LocalName),
        "PropertyGroup" => group.Elements().Select(static property => "$(" + property.Name.LocalName),
        _ => group.Elements().Attributes().Where(static output => output.Name.LocalName is "ItemName" or "PropertyName").Select(static output => (output.Name.LocalName == "ItemName" ? "@(" : "$(") + output.Value),
    });

    private static bool Uses(XElement target, HashSet<string> names) =>
        target.DescendantsAndSelf().Any(element => element.Attributes().Select(static attribute => attribute.Value).Concat(element.Nodes().OfType<XText>().Select(static text => text.Value))
            .Any(text => HasCSharp(text) || Reference().Matches(text).Any(name => names.Contains((name.Groups["property"].Success ? "$(" : "@(") + name.Groups["name"].Value)))) ||
        target.Descendants().Attributes("Include").SelectMany(static include => Names(include.Value)).Any(static include => include.Contains('*', StringComparison.Ordinal) && CSharpPattern.Takes(include));

    private static bool HasCSharp(string text) => CSharpFile().IsMatch(text);

    [GeneratedRegex(@"\.cs\b", RegexOptions.IgnoreCase)]
    private static partial Regex CSharpFile();

    // @(Compile), %(Compile.FullPath) and $(Name). A name can have hyphens, and an arrow can follow it.
    [GeneratedRegex(@"(?:@|(?<property>\$)|%(?=\([^)]*\.))\(\s*(?<name>[\w-]*\w)")]
    private static partial Regex Reference();
}
