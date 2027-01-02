// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using Microsoft.Build.Exceptions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.FastEdits.Projects;
using NetWasm.Hosting.Build.MsBuild;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.FastEdits.MsBuild;

/// <summary>Finds out about the project what no property and no item tells. Whatever goes wrong here costs only the fast edits.</summary>
public sealed class NetWasmViewProjectTask : MsBuildTask
{
    private readonly IProjectViewer _projects;

    public NetWasmViewProjectTask()
        : this(new ProjectViewer(new TargetChecker(), new ConditionFileFinder(), new SearchedFileFinder()))
    {
    }

    internal NetWasmViewProjectTask(IProjectViewer projects) => _projects = projects ?? throw new ArgumentNullException(nameof(projects));

    [Required]
    public string Project { get; set; } = "";

    /// <summary>The project's file, all that it imports, and what each build looks for and found.</summary>
    [Output]
    public ITaskItem[] Files { get; private set; } = [];

    /// <summary>Where a new C# file can belong to the project.</summary>
    [Output]
    public ITaskItem[] Folders { get; private set; } = [];

    /// <summary>The C# files that the project names.</summary>
    [Output]
    public ITaskItem[] Compiled { get; private set; } = [];

    /// <summary>Why an edit could show something else than a build, or empty.</summary>
    [Output]
    public string Obstacle { get; private set; } = "";

    /// <summary>What each build or a condition of the project looks for and did not find.</summary>
    [Output]
    public ITaskItem[] Missing { get; private set; } = [];

    /// <summary>The C# files and folders that a condition of the project looks for and found.</summary>
    [Output]
    public ITaskItem[] Found { get; private set; } = [];

    /// <summary>The properties that the build was given, each with its value. None if a new C# file needs a build.</summary>
    [Output]
    public ITaskItem[] Properties { get; private set; } = [];

    /// <summary>Whether an evaluation tells what a new C# file is for the project.</summary>
    [Output]
    public bool TakesNewFiles { get; private set; }

    public override bool Execute()
    {
        try
        {
            var properties = ((IBuildEngine6)BuildEngine).GetGlobalProperties();
            var view = _projects.View(Path.GetFullPath(Project), properties);
            (Files, Folders, Compiled, Missing, Obstacle) = (Items(view.Files), Items(view.Folders), Items(view.Compiled), Items(view.Missing), view.Obstacle ?? "");
            // A command line has no other way for such a value.
            if (!view.Conditions.AreAll || properties.Values.Any(static value => value.Contains('"', StringComparison.Ordinal))) return true;
            (Found, TakesNewFiles) = (Items(view.Conditions.Found), true);
            Properties = [.. properties.Select(static property => new TaskItem(LiteralText.Of(property.Key), new Dictionary<string, string> { [NetWasmAllowEditsTask.Value] = LiteralText.Of(property.Value) }))];
        }
        catch (Exception failure) when (failure is InvalidProjectFileException or IOException or UnauthorizedAccessException or XmlException)
        {
            Obstacle = failure.Message;
        }
        return true;
    }

    private static ITaskItem[] Items(System.Collections.Immutable.ImmutableArray<string> paths) => [.. paths.Select(static path => new TaskItem(LiteralText.Of(path)))];
}
