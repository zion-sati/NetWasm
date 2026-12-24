// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>Writes the module of a host whose caller loads the app's module and files.</summary>
public sealed class NetWasmWriteCustomHostTask : Microsoft.Build.Utilities.Task
{
    private readonly ICustomHostFileWriter _writer;
    private readonly IPageHostFileSelector _files;

    public NetWasmWriteCustomHostTask()
        : this(
            new CustomHostFileWriter(
                new JavaScriptExportValidator(JavaScriptExportReservedNames.Page, new PageUnsupportedJavaScriptExportDescriber()),
                new CustomHostModuleWriter(),
                new CustomHostDeclarationWriter(new JavaScriptAppDeclarationWriter(
                    new PageJavaScriptExportDeclarer(new PageJavaScriptExportParameterNamer())))),
            new PageHostFileSelector())
    {
    }

    internal NetWasmWriteCustomHostTask(ICustomHostFileWriter writer, IPageHostFileSelector files)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    [Required] public string BundlePath { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    [Required] public string DeclarationPath { get; set; } = string.Empty;
    [Required] public ITaskItem[] Exports { get; set; } = [];
    // The published files (RelativePath, Role, Sha256 and Size).
    [Required] public ITaskItem[] PublishedFiles { get; set; } = [];
    // Whether the program uses files, which the module then mounts.
    public bool FileMounts { get; set; }

    public override bool Execute()
    {
        try
        {
            // The caller passes the program itself, already compiled.
            _writer.Write(new(
                Path.GetFullPath(BundlePath),
                Path.GetFullPath(OutputPath),
                Path.GetFullPath(DeclarationPath),
                JavaScriptExportItems.Read(Exports),
                [.. _files.Select(PublishedFiles).Where(file => file.Kind != "program")])
            {
                FileMounts = FileMounts,
            });
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK129: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
