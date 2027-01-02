// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.HotReload;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>
/// Puts hot reload's page side into a site (Files, with RelativePath, and StartsProgram and NativeLibraries where they apply):
/// SiteFiles is the site with it. RecordPath is the build's record, which NetWasmPlaceHotReloadRecordTask places last.
/// </summary>
public sealed class NetWasmWriteHotReloadSiteTask : Microsoft.Build.Utilities.Task
{
    private readonly IHotReloadSiteWriter _writer;

    public NetWasmWriteHotReloadSiteTask() : this(HotReloadSiteWriterFactory.Create()) { }

    internal NetWasmWriteHotReloadSiteTask(IHotReloadSiteWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    public ITaskItem[] Files { get; set; } = [];
    [Required] public string ModuleSitePath { get; set; } = string.Empty;
    [Required] public string ModuleSourcePath { get; set; } = string.Empty;
    [Required] public string OutputDirectory { get; set; } = string.Empty;

    [Output] public ITaskItem[] SiteFiles { get; private set; } = [];
    [Output] public string RecordPath { get; private set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            var site = _writer.Write(new([.. Files.Select(Read)], ModuleSitePath, ModuleSourcePath, OutputDirectory));
            SiteFiles =
            [
                .. Files.Select((item, index) => site.Replaced.TryGetValue(index, out var source) ? LiteralItem.Copy(item, source) : item),
                .. site.Added.Select(Added),
            ];
            RecordPath = site.Record.SourcePath;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.LogError($"NWSDK136: the site's hot reload files could not be written: {exception.Message}");
            return false;
        }
    }

    private static ITaskItem Added(HotReloadSiteFile file)
    {
        var item = LiteralItem.Of(file.SourcePath);
        item.SetText("RelativePath", file.SitePath);
        item.SetText("CopyToPublishDirectory", "PreserveNewest");
        return item;
    }

    private static HotReloadSiteFile Read(ITaskItem item) => new(
        item.GetMetadata("FullPath"), item.GetMetadata("RelativePath").Replace('\\', '/'),
        string.Equals(item.GetMetadata("StartsProgram"), "true", StringComparison.OrdinalIgnoreCase),
        item.GetMetadata("NativeLibraries").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}

/// <summary>Replaces the record of a site's newest build in one step. A page takes a build only once it reads its record.</summary>
public sealed class NetWasmPlaceHotReloadRecordTask : Microsoft.Build.Utilities.Task
{
    private readonly IChangedFileWriter _files;

    public NetWasmPlaceHotReloadRecordTask() : this(new ChangedFileWriter()) { }

    internal NetWasmPlaceHotReloadRecordTask(IChangedFileWriter files)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    [Required] public string RecordPath { get; set; } = string.Empty;
    [Required] public string Destination { get; set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            _files.Write(Destination, File.ReadAllBytes(RecordPath));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.LogError($"NWSDK136: the site's hot reload record could not be written: {exception.Message}");
            return false;
        }
    }
}
