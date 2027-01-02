// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.HotReload;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>Those of a build's files that people write: a change of one of them asks for a build, and one that a build makes does not.</summary>
public sealed class NetWasmFindWrittenFilesTask : Microsoft.Build.Utilities.Task
{
    // Of a project that this one references. Only one that NetWasm builds has them.
    private const string ProjectFolder = "NetWasmProjectFolder";
    private const string ProjectOutput = "NetWasmProjectOutput";
    // MSBuild gives it to all that another project hands over.
    private const string ProjectFile = "MSBuildSourceProjectFile";

    private readonly IWrittenFileFinder _files;

    public NetWasmFindWrittenFilesTask() : this(new WrittenFileFinder(WrittenFileFinder.OfThisSystem)) { }

    internal NetWasmFindWrittenFilesTask(IWrittenFileFinder files)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public ITaskItem[] Files { get; set; } = [];

    [Required] public string ProjectDirectory { get; set; } = string.Empty;

    /// <summary>The folders that the project's builds write to, with semicolons between them.</summary>
    [Required] public string Output { get; set; } = string.Empty;

    public ITaskItem[] References { get; set; } = [];

    [Output] public ITaskItem[] Written { get; private set; } = [];

    public override bool Execute()
    {
        Written = [.. _files.Find([.. Files.Select(static file => file.GetMetadata("FullPath"))], [Folders(ProjectDirectory, Output), .. References.SelectMany(Folders)]).Select(LiteralItem.Of)];
        return true;
    }

    private static IEnumerable<ProjectFolders> Folders(ITaskItem reference)
    {
        if (reference.GetMetadata(ProjectFolder) is { Length: > 0 } folder) return [Folders(folder, reference.GetMetadata(ProjectOutput))];
        // Another project does not say where it writes. Its folder can be inside this one's, where names do not count.
        return reference.GetMetadata(ProjectFile) is { Length: > 0 } file
            ? [new(Path.GetDirectoryName(file)!, ["bin", "obj", Path.GetDirectoryName(reference.GetMetadata("FullPath"))!])]
            : [];
    }

    private static ProjectFolders Folders(string project, string output) => new(project, output.Split(';'));
}
