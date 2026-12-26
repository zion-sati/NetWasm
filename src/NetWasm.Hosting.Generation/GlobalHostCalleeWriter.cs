// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Finds a global function, which an import without a module names.</summary>
public sealed class GlobalHostCalleeWriter : IHostCalleeWriter
{
    private const string Prefix = "globalThis.";

    private static readonly HostHelper Helper = new("host-function.mjs", "globalFunction");

    public HostExpression? Write(HostInteropImport import)
    {
        ArgumentNullException.ThrowIfNull(import);
        var function = import.Function ?? import.Name;
        return import.Module == HostModuleName.Host && function.StartsWith(Prefix, StringComparison.Ordinal)
            ? new($"globalFunction(\"{JsonEncodedText.Encode(function)}\")", [Helper])
            : null;
    }
}
