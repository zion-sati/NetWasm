// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>What the JavaScript host of a module is written from: its interop, and the version of the host's code.</summary>
public sealed record ModuleHostInterface(string InteropManifestPath, string HostVersion)
{
    /// <summary>The custom section with the id of a module's interface. The host written for the module has the same id.</summary>
    public const string SectionName = "netwasm.interface";
}
