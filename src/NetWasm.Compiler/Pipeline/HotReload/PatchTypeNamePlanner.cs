// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The names go as a file of type names, which the program puts together with its own.
internal sealed class PatchTypeNamePlanner(ISymbolSidecarWriter sidecars) : IPatchTypeNamePlanner
{
    // The program takes them from the patch itself, so no build has to be told from another.
    private static readonly string NoBuild = new('0', SymbolSidecarWriter.BuildIdLength);

    private readonly ISymbolSidecarWriter _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));

    public PatchSymbolNames? Plan(ImmutableArray<RuntimeTypeSymbol> types, int receiver, int nextAddress, int endAddress)
    {
        var file = _sidecars.Write(SymbolSidecarKind.Type, NoBuild,
            [.. types.Select(static type => new SymbolSidecarEntry(type.TypeId, [type.Name, type.Namespace, type.FullName, type.DisplayName]))]).Bytes;
        var address = (nextAddress + 7) & ~7;
        return file.Length > endAddress - address
            ? null
            : new([new(receiver, [new(address, IsAddress: true), new(file.Length)])], [new(address, [.. file])]);
    }
}
