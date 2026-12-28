// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.Build.Evaluation;

namespace NetWasm.FastEdits.Projects;

/// <summary>Evaluates the project once more, with the MSBuild that runs the build.</summary>
internal sealed class ProjectViewer(ITargetChecker targets) : IProjectViewer
{
    private readonly ITargetChecker _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public ProjectView View(string project, IReadOnlyDictionary<string, string> properties)
    {
        ArgumentException.ThrowIfNullOrEmpty(project);
        ArgumentNullException.ThrowIfNull(properties);
        // One of its own: that of the build keeps what it has read.
        using var collection = new ProjectCollection(properties.ToDictionary());
        var view = new Project(project, null, null, collection);
        var folder = view.DirectoryPath;
        var compiled = view.GetItems("Compile").Select(item => Path.GetFullPath(item.EvaluatedInclude, folder)).Distinct().ToImmutableArray();
        var folders = view.GetAllGlobs().SelectMany(static glob => glob.IncludeGlobs).Where(CSharpPattern.Takes).Select(glob => Path.GetFullPath(CSharpPattern.Folder(glob), folder))
            .Concat(compiled.Select(static file => Path.GetDirectoryName(file)!)).Append(folder);
        return new([.. view.Imports.Select(static import => import.ImportedProject.FullPath).Prepend(view.FullPath).Distinct()], Outermost(folders), compiled, _targets.Find(view));
    }

    private static ImmutableArray<string> Outermost(IEnumerable<string> folders)
    {
        var all = folders.Select(Path.TrimEndingDirectorySeparator).Distinct().ToList();
        return [.. all.Where(folder => !all.Exists(other => folder.StartsWith(other + Path.DirectorySeparatorChar, StringComparison.Ordinal))).Order(StringComparer.Ordinal)];
    }
}
