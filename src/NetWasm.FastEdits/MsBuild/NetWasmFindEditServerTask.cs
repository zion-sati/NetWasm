// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.HotReload;

namespace NetWasm.FastEdits.MsBuild;

/// <summary>
/// Whether the development server of the <c>dotnet watch</c> that runs this task looks after the C# files of a site. It runs none
/// for a page with a server of its own, or for a page that the project it watches only references.
/// </summary>
public sealed class NetWasmFindEditServerTask : Microsoft.Build.Utilities.Task
{
    private readonly IDevelopmentServerReader _servers;
    private readonly int _process;

    public NetWasmFindEditServerTask() : this(new DevelopmentServerReader(new RunningProcessFinder(new ProcessExitReader())), Environment.ProcessId) { }

    internal NetWasmFindEditServerTask(IDevelopmentServerReader servers, int process)
    {
        _servers = servers ?? throw new ArgumentNullException(nameof(servers));
        _process = process;
    }

    [Required]
    public string SiteMapPath { get; set; } = "";

    [Output]
    public bool Watches { get; private set; }

    public override bool Execute()
    {
        Watches = _servers.Read(SiteMapPath) is { Edits: true } server && server.Owner == _process;
        return true;
    }
}
