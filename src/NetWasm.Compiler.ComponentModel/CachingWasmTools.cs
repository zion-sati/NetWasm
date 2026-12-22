// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel;

/// <summary>
/// Reuses the results of wasm-tools commands that are pure functions of their files:
/// reading a WIT package, a world's dummy core module, and parsing text. Each build
/// asked them of the same WIT packages again, a Node process apiece. A result is kept
/// under the command, its arguments and its input files' contents; only successes
/// are kept, and a command that names a directory always runs.
/// </summary>
public sealed class CachingWasmTools : IWasmTools
{
    private readonly IWasmTools _tools;
    private readonly IWasmToolsCacheKeyBuilder _keys;
    private readonly IWasmToolsCacheLookup _lookup;
    private readonly IWasmToolsCacheStore _store;

    internal CachingWasmTools(
        IWasmTools tools,
        IWasmToolsCacheKeyBuilder keys,
        IWasmToolsCacheLookup lookup,
        IWasmToolsCacheStore store)
    {
        _tools = tools ?? throw new ArgumentNullException(nameof(tools));
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _lookup = lookup ?? throw new ArgumentNullException(nameof(lookup));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public ToolResult Run(params IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var values = arguments.ToImmutableArray();
        if (_keys.Build(values) is not { } key)
        {
            return _tools.Run(values);
        }
        if (_lookup.Find(key) is { } cached)
        {
            return cached;
        }
        var result = _tools.Run(values);
        _store.Store(key, result);
        return result;
    }
}
