// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>Completes the bundle of the host that runs a command program, once the build's files are known.</summary>
public sealed class NetWasmWriteCommandHostTask : Microsoft.Build.Utilities.Task
{
    private readonly ICommandHostFileWriter _writer;
    private readonly IPageHostFileSelector _files;

    public NetWasmWriteCommandHostTask()
        : this(
            new CommandHostFileWriter(new CommandHostModuleWriter(new HostFileListWriter()), new CommandRunDeclarationWriter()),
            new PageHostFileSelector())
    {
    }

    internal NetWasmWriteCommandHostTask(ICommandHostFileWriter writer, IPageHostFileSelector files)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    [Required] public string BundlePath { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    [Required] public string DeclarationPath { get; set; } = string.Empty;
    // The published files (RelativePath, Role, Sha256 and Size).
    [Required] public ITaskItem[] PublishedFiles { get; set; } = [];
    // Whether the program uses files, which the module then mounts.
    public bool FileMounts { get; set; }

    public override bool Execute()
    {
        try
        {
            _writer.Write(new(
                Path.GetFullPath(BundlePath),
                Path.GetFullPath(OutputPath),
                Path.GetFullPath(DeclarationPath),
                _files.Select(PublishedFiles),
                FileMounts));
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK132: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
