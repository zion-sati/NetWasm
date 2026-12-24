// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel;

public interface IWitCoreBindingResolver
{
    WitDocument Resolve(string witPath, WitDocument document, WitWorld world);
}

public sealed class WitCoreBindingResolver(
    IWasmTools tools,
    IWitWorldSpecifierFormatter worldSpecifiers,
    IWitCoreBindingApplier bindings) : IWitCoreBindingResolver
{
    private readonly IWasmTools _tools = tools ??
        throw new ArgumentNullException(nameof(tools));
    private readonly IWitWorldSpecifierFormatter _worldSpecifiers = worldSpecifiers ??
        throw new ArgumentNullException(nameof(worldSpecifiers));
    private readonly IWitCoreBindingApplier _bindings = bindings ??
        throw new ArgumentNullException(nameof(bindings));

    public WitDocument Resolve(string witPath, WitDocument document, WitWorld world)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(witPath);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(world);

        var result = _tools.Run(
            "component",
            "embed",
            witPath,
            "--world",
            _worldSpecifiers.Format(world),
            "--dummy",
            "-t");
        if (result.ExitCode != 0)
        {
            throw ComponentException.Invalid(
                $"invalid WIT core binding inventory: {NormalizeError(result.StandardError)}");
        }

        return _bindings.Apply(document, world, result.StandardOutput);
    }

    private static string NormalizeError(string error)
    {
        var normalized = error.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return normalized.Length == 0
            ? "wasm-tools reported an unknown error"
            : normalized;
    }
}
