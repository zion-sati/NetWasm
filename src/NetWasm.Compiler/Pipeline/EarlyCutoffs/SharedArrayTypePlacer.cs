// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A shared array converts by the element in its header, which the runtime looks up in one table of the program. With an edit that adds
/// types it is written again where edits have their room, and the runtime takes it in place of the one it has.
/// </summary>
internal sealed class SharedArrayTypePlacer(IAppendedTypePlacer types, ISharedArrayTableExtender tables, IStaticImageReader images, IRuntimeImportResolver runtimeImports)
    : IAppendedTypePlacer
{
    private const int EntryWords = 3;

    private readonly IAppendedTypePlacer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ISharedArrayTableExtender _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly IStaticImageReader _images = images ?? throw new ArgumentNullException(nameof(images));
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        if (!_types.Place(request, kept, written, metadata).Holds(out var placed, out var obstacle)) return CutoffFinding<KeptCompilation>.Blocked(obstacle);
        if (placed is not { AppendedTypes: { } added, Facts.PatchLedger: { } ledger } ||
            !placed.Plans.Numbers.StaticData.TryGetValue(new(StaticDataKind.SharedArrayTargets, ""), out var first)) return placed;
        var held = _images.Read(placed.Compile.Module, ledger.EndAddress).AsSpan(first.Address, first.Size);
        if (_tables.Extend(held, ledger.Types, placed.Plans.Numbers) is not { } table) return placed;
        var alignment = WasmTargetLayout.For(request.Options.Target).ObjectReferenceAlignment;
        var address = ManagedTypeLayoutCompiler.Align(ledger.NextAddress, Math.Max(sizeof(int), alignment));
        if (table.Length > ledger.EndAddress - address) return CutoffFinding<KeptCompilation>.Blocked("the room for the static data of edits is full");
        var registered = new SharedArrayTargetTable(address, (table.Length / sizeof(int) - SharedArrayTargetDataBuilder.ShapeCount) / EntryWords);
        return placed with
        {
            Facts = placed.Facts with { PatchLedger = ledger with { NextAddress = address + table.Length } },
            AppendedTypes = added with
            {
                Data = added.Data.Add(new(address, [.. table])),
                Registrations = added.Registrations.Add(new(_runtimeImports.Resolve(RuntimeImportSymbol.RegisterSharedArrays, placed.Plans.Target.RuntimeImportSelection),
                    [new(registered.Address, IsAddress: true), new(registered.Count)])),
                SharedArrays = registered,
            },
        };
    }
}
