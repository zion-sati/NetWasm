// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Browser;

/// <summary>What the JavaScript host of a linked raw module is written from.</summary>
public sealed record BrowserHostProgramRequest
{
    /// <param name="interop">The interop manifest of the program's compilation.</param>
    /// <param name="module">The linked module.</param>
    /// <param name="helperFolder">
    /// Where the host imports NetWasm.Hosting's JavaScript from, without a slash at its end. A host that is imported from a
    /// blob needs the folder's whole URL.
    /// </param>
    public BrowserHostProgramRequest(HostInteropManifest interop, byte[] module, string helperFolder)
    {
        ArgumentNullException.ThrowIfNull(interop);
        ArgumentNullException.ThrowIfNull(module);
        ArgumentException.ThrowIfNullOrWhiteSpace(helperFolder);
        Interop = interop;
        Module = module;
        HelperFolder = helperFolder;
    }

    public HostInteropManifest Interop { get; }

    public byte[] Module { get; }

    public string HelperFolder { get; }

    /// <summary>The clocks, the random source and the network the program may use. All of them unless set.</summary>
    public HostGrants Grants { get; init; } = HostGrants.All;
}
