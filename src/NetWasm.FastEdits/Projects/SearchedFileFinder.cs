// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NetWasm.FastEdits.Projects;

/// <summary>Each of these files is looked for by its name in a folder and in all above it.</summary>
internal sealed partial class SearchedFileFinder : ISearchedFileFinder
{
    // The nearest one is taken, but it may look for the next one itself.
    private static readonly ImmutableArray<string> Nearest = ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "Directory.Build.rsp", "global.json"];

    // NuGet takes one of each folder.
    private static readonly ImmutableArray<string> Settings = ["nuget.config", "NuGet.config", "NuGet.Config"];

    private const string EditorConfig = ".editorconfig";

    private const string GlobalConfig = ".globalconfig";

    public SearchedFiles FindForProject(string project)
    {
        ArgumentException.ThrowIfNullOrEmpty(project);
        var folder = Path.GetDirectoryName(project)!;
        var (found, missing) = (new SortedSet<string>(StringComparer.Ordinal), new SortedSet<string>(StringComparer.Ordinal));
        foreach (var name in Nearest) Look([folder], name, IsAlone, found, missing);
        foreach (var name in Settings) Look([folder], name, static _ => false, found, missing);
        // NuGet has a lock's name with that of the project, too.
        foreach (var name in (string[])["MSBuild.rsp", "packages.lock.json", $"packages.{Path.GetFileNameWithoutExtension(project).Replace(' ', '_')}.lock.json"])
        {
            var path = Path.Combine(folder, name);
            (File.Exists(path) ? found : missing).Add(path);
        }
        return new([.. found], [.. missing]);
    }

    public SearchedFiles FindForSources(IEnumerable<string> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var (found, missing) = (new SortedSet<string>(StringComparer.Ordinal), new SortedSet<string>(StringComparer.Ordinal));
        var folders = sources.Select(static source => Path.GetDirectoryName(source)!).Distinct().ToList();
        Look(folders, EditorConfig, IsRoot, found, missing);
        Look(folders, GlobalConfig, static _ => false, found, missing);
        return new([.. found], [.. missing]);
    }

    private static void Look(IEnumerable<string> folders, string name, Predicate<string> isLast, SortedSet<string> found, SortedSet<string> missing)
    {
        foreach (var start in folders)
        {
            for (var folder = start; folder is not null; folder = Path.GetDirectoryName(folder))
            {
                var path = Path.Combine(folder, name);
                // Another start came by here and has seen all above.
                if (found.Contains(path) || missing.Contains(path)) break;
                if (!File.Exists(path)) missing.Add(path);
                else if (found.Add(path) && isLast(path)) break;
            }
        }
    }

    // GetPathOfFileAbove and GetDirectoryNameOfFileAbove.
    private static bool IsAlone(string path) => !File.ReadAllText(path).Contains("OfFileAbove", StringComparison.OrdinalIgnoreCase);

    // The C# compiler takes this word only before the first section.
    private static bool IsRoot(string path) => File.ReadLines(path).TakeWhile(static line => !line.TrimStart().StartsWith('[')).Any(static line => Root().IsMatch(line));

    [GeneratedRegex(@"^\s*root\s*[=:]\s*true\s*(?:[#;].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Root();
}
