// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

/// <summary>What a JavaScript host needs to know of the module it runs.</summary>
/// <param name="Imports">The functions the module imports.</param>
/// <param name="InterfaceId">The id the link gave the module's interface.</param>
/// <param name="HasAsynchronousMain">Whether the module's Main returns to the host while it waits.</param>
internal sealed record HostModule(ImmutableArray<WasmFunctionImport> Imports, string InterfaceId, bool HasAsynchronousMain);

internal interface IHostModuleReader
{
    /// <summary>Reads a linked module, or returns null when its types are of a form the reader does not know.</summary>
    HostModule? Read(string modulePath);
}
