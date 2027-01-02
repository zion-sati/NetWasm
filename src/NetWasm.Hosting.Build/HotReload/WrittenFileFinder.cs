// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>
/// The folders of a project say what its builds write, and not their names: a project can be below a folder named bin, and have
/// sources in one such as Models/bin. Names count only for files of nobody that this build knows.
/// </summary>
internal sealed class WrittenFileFinder(StringComparison paths) : IWrittenFileFinder
{
    // Linux alone tells names apart by their case.
    public static readonly StringComparison OfThisSystem = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static readonly string[] OutputNames = ["bin", "obj"];

    public IReadOnlyList<string> Find(IReadOnlyList<string> files, IReadOnlyList<ProjectFolders> projects)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(projects);
        var known = projects.Select(static project => Resolve(project.Project, ".")).ToArray();
        // Some projects build into their own folder, or one above it. Nothing tells their output from the sources by its place.
        var output = projects.SelectMany(static project => project.Output.Where(static folder => folder.Length > 0).Select(folder => Resolve(project.Project, folder)))
            .Where(folder => !known.Any(project => project.StartsWith(folder, paths))).ToArray();
        return [.. files.Where(file => !Has(output, file) && (Has(known, file) || !IsNamedAsOutput(Path.GetRelativePath(known[0], file))))];
    }

    private bool Has(string[] folders, string file) => folders.Any(folder => file.StartsWith(folder, paths));

    private bool IsNamedAsOutput(string path) => path.Split('/', '\\')[..^1].Any(part => OutputNames.Any(name => part.Equals(name, paths)));

    // With a separator at its end, or a folder would have the files of each that begins with its name. A project may write either one.
    private static string Resolve(string project, string folder) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder.Replace('\\', Path.DirectorySeparatorChar), project)) + Path.DirectorySeparatorChar;
}
