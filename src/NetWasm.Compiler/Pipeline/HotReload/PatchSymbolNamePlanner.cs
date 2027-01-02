// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class PatchSymbolNamePlanner(IRuntimeImportResolver runtimeImports) : IPatchSymbolNamePlanner
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public PatchSymbolNames? Plan(ImmutableArray<WasmStackTraceSymbol> symbols, int nextAddress, int endAddress, RuntimeImportSelection imports)
    {
        var addresses = new Dictionary<string, int>(StringComparer.Ordinal);
        var named = ImmutableArray.CreateBuilder<PatchStartCall>(symbols.Length);
        var namer = _runtimeImports.Resolve(RuntimeImportSymbol.StackTraceRenameSymbol, imports);
        var texts = ImmutableArray.CreateBuilder<DataSegment>();
        // UTF-16 text starts at an even address.
        var next = nextAddress + (nextAddress & 1);
        foreach (var symbol in symbols)
        {
            if (!addresses.TryGetValue(symbol.Name, out var address))
            {
                var text = Encoding.Unicode.GetBytes(symbol.Name);
                if (text.Length > endAddress - next) return null;
                address = next;
                next += text.Length;
                addresses.Add(symbol.Name, address);
                texts.Add(new(address, ImmutableCollectionsMarshal.AsImmutableArray(text)));
            }
            named.Add(new(namer, [new(symbol.Id), new(address, IsAddress: true), new(symbol.Name.Length)]));
        }
        return new(named.MoveToImmutable(), texts.ToImmutable());
    }
}
