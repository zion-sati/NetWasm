// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>Writes the files of a hot-reload build that its page opens next.</summary>
public sealed class NetWasmWriteStartupFilesTask : Microsoft.Build.Utilities.Task
{
    private readonly IPageHostFileSelector _files;
    private readonly IHostFileJsonWriter _writer;

    public NetWasmWriteStartupFilesTask() : this(new PageHostFileSelector(), new HostFileJsonWriter()) { }

    internal NetWasmWriteStartupFilesTask(IPageHostFileSelector files, IHostFileJsonWriter writer)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    // The published files: RelativePath, Role, Size and Sha256.
    [Required] public ITaskItem[] PublishedFiles { get; set; } = [];
    [Required] public string OutputPath { get; set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            File.WriteAllText(Path.GetFullPath(OutputPath), _writer.Write(_files.Select(PublishedFiles)));
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK135: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
