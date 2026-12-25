// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.MsBuild;

public sealed class NetWasmWriteBrowserBootstrapEntryTask : Microsoft.Build.Utilities.Task
{
    private readonly IBrowserBootstrapEntryWriter _writer;

    public NetWasmWriteBrowserBootstrapEntryTask()
        : this(new BrowserBootstrapEntryWriter())
    {
    }

    internal NetWasmWriteBrowserBootstrapEntryTask(IBrowserBootstrapEntryWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    [Required] public string HostingBrowserModulePath { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    public ITaskItem[] Modules { get; set; } = [];
    // Whether a page may call executeNetWasm with a request of its own.
    public bool ExportsExecution { get; set; } = true;

    public override bool Execute()
    {
        try
        {
            _writer.Write(new(
                Path.GetFullPath(HostingBrowserModulePath),
                Path.GetFullPath(OutputPath),
                [.. Modules.Select(module => new BrowserJavaScriptModule(
                    module.GetMetadata("Module"), Path.GetFullPath(module.ItemSpec)))])
            {
                ExportsExecution = ExportsExecution,
            });
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK042: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
