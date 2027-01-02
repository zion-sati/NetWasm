// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Xml.Linq;

namespace NetWasm.FastEdits.Tests;

/// <summary>
/// An edit reaches the page without the steps of a build. So each step of our targets has a line in build-steps.txt, under what an
/// edit does in its place. Whoever adds a step or a task finds out here that an edit does not run it.
/// </summary>
public sealed class BuildStepTests
{
    private const string List = "tests/NetWasm.FastEdits.Tests/build-steps.txt";
    // Their tasks don't matter: no edit's page has the step.
    private const string Elsewhere = "in no build of a page under dotnet watch";

    private static readonly HashSet<string> NoTasks = ["PropertyGroup", "ItemGroup", "Message", "Warning", "Error", "OnError"];

    [Fact]
    public void EveryStepOfOurTargetsHasAPlace()
    {
        var root = Root();
        var listed = Listed(File.ReadAllLines(Path.Combine(root, List)));
        var steps = Steps(Path.Combine(root, "src"));

        Assert.True(steps.Count > 100, "The targets were not found.");
        Assert.Empty(steps.Keys.Except(listed.Keys).Select(static step => $"{step} is new. Give it a place in {List}."));
        Assert.Empty(listed.Keys.Except(steps.Keys).Select(static step => $"{step} is gone from the targets. Take it out of {List}."));
        Assert.Empty(steps.Where(step => listed[step.Key] is { } tasks && tasks != step.Value).Select(step => $"{step.Key} has other tasks now ({step.Value}). Is its place in {List} still right?"));
    }

    // By its name a step's tasks, or null where they don't matter.
    private static Dictionary<string, string?> Listed(string[] lines)
    {
        var listed = new Dictionary<string, string?>();
        var place = "";
        foreach (var line in lines.Where(static line => line.Length > 0))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal)) place = line[3..];
            else if (line[0] != '#') listed.Add(line.Split(": ")[0], place == Elsewhere ? null : line.Split(": ").ElementAtOrDefault(1) ?? "");
        }
        return listed;
    }

    private static Dictionary<string, string> Steps(string sources) => Directory.EnumerateFiles(sources, "*.*", SearchOption.AllDirectories)
        .Where(static file => Path.GetExtension(file) is ".targets" or ".props")
        // Those of builds of the repository, and the libraries that it builds.
        .Where(file => !Path.GetRelativePath(sources, file).Split(Path.DirectorySeparatorChar).Any(static folder => folder is "bin" or "obj" or "libraries"))
        .SelectMany(static file => XDocument.Load(file).Descendants().Where(static element => element.Name.LocalName == "Target"))
        .ToDictionary(static target => target.Attribute("Name")!.Value,
            static target => string.Join(", ", target.Elements().Select(static element => element.Name.LocalName).Where(static name => !NoTasks.Contains(name)).Distinct().Order(StringComparer.Ordinal)));

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "NetWasm.slnx"))) folder = folder.Parent!;
        return folder.FullName;
    }
}
