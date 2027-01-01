// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Finds a function in one of the app's modules.</summary>
public sealed class ModuleHostCalleeWriter : IHostCalleeWriter
{
    private static readonly HostHelper Helper = new("host-function.mjs", "hostFunction") { ReadsModules = true };

    public HostExpression? Write(HostInteropImport import)
    {
        ArgumentNullException.ThrowIfNull(import);
        return import.Module == HostModuleName.Host
            ? null
            : new($"hostFunction(modules, {JavaScriptText.Quote(import.Module)}, {JavaScriptText.Quote(import.Function ?? import.Name)}, observeImport)", [Helper]);
    }
}
