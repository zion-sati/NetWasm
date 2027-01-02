// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Build.Construction;
using Microsoft.Build.Evaluation;

namespace NetWasm.FastEdits.Projects;

/// <summary>
/// A new C# file is one more item of the project, unless a condition or a function asks for files: then the options of the C# compiler can be
/// others too, and nobody compares those. The files of the SDK and of packages read none of the project's with functions.
/// </summary>
internal sealed partial class ConditionFileFinder : IConditionFileFinder
{
    public ConditionFiles Find(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var asked = new SortedSet<string>(StringComparer.Ordinal);
        var areAll = true;
        foreach (var file in project.Imports.Select(static import => import.ImportedProject).Prepend(project.Xml).DistinctBy(static file => file.FullPath))
        {
            var isOwn = TargetChecker.IsOwn(project, file.FullPath);
            // A target runs in each build and decides anew. TargetChecker has seen what it does with C# files.
            foreach (var condition in file.AllChildren.Where(static element => !IsInTarget(element)).Select(static element => element.Condition).Where(static condition => condition is not null && Asks().IsMatch(condition)))
            {
                var paths = Path().Matches(condition);
                areAll &= !isOwn || paths.Count == Asks().Count(condition);
                asked.UnionWith(paths.Select(path => project.ExpandString(path.Groups["path"].Value)).Where(static path => path.Length > 0)
                    .Select(path => System.IO.Path.GetFullPath(path.Replace('\\', System.IO.Path.DirectorySeparatorChar), project.DirectoryPath)));
            }
            areAll &= !isOwn || !Reads().IsMatch(file.RawXml);
        }
        return new([.. asked.Where(static path => !System.IO.Path.Exists(path))],
            [.. asked.Where(static path => Directory.Exists(path) || (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && File.Exists(path)))], areAll);
    }

    private static bool IsInTarget(ProjectElement element) => element is ProjectTargetElement || element.AllParents.Any(static parent => parent is ProjectTargetElement);

    [GeneratedRegex(@"\bExists\s*\(", RegexOptions.IgnoreCase)]
    private static partial Regex Asks();

    [GeneratedRegex(@"\bExists\s*\(\s*'(?<path>[^']*)'\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex Path();

    [GeneratedRegex(@"\[\s*System\.IO\.(?:File|Directory)\w*\s*\]", RegexOptions.IgnoreCase)]
    private static partial Regex Reads();
}
