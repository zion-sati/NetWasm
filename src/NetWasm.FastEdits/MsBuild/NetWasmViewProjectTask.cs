// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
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
        : this(new ProjectViewer(new TargetChecker()))
    {
    }

    internal NetWasmViewProjectTask(IProjectViewer projects) => _projects = projects ?? throw new ArgumentNullException(nameof(projects));

    [Required]
    public string Project { get; set; } = "";

    /// <summary>The project's file and all that it imports.</summary>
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

    public override bool Execute()
    {
        try
        {
            var view = _projects.View(Path.GetFullPath(Project), ((IBuildEngine6)BuildEngine).GetGlobalProperties());
            (Files, Folders, Compiled, Obstacle) = (Items(view.Files), Items(view.Folders), Items(view.Compiled), view.Obstacle ?? "");
        }
        catch (Exception failure) when (failure is InvalidProjectFileException or IOException or UnauthorizedAccessException or XmlException)
        {
            Obstacle = failure.Message;
        }
        return true;
    }

    private static ITaskItem[] Items(System.Collections.Immutable.ImmutableArray<string> paths) => [.. paths.Select(static path => new TaskItem(LiteralText.Of(path)))];
}
