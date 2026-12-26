// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedStringPlanner(IStringObjectEncoder encoder) : IEditedStringPlanner
{
    private readonly IStringObjectEncoder _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));

    public CutoffFinding<EditedStrings> Plan(EditedMethods analyzed, PatchLedger? ledger, UnitAnswers last, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(last);
        if (ledger is null) return EditedStrings.None(null);
        var layout = WasmTargetLayout.For(target);
        var earlier = ledger.Strings.ToDictionary(static added => Text(added.CodeUnits), static added => added.Address, StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<string, StringLayout>(StringComparer.Ordinal);
        var strings = ledger.Strings.ToBuilder();
        var segments = ImmutableArray.CreateBuilder<DataSegment>();
        var next = ledger.NextAddress;
        var missing = analyzed.Methods.SelectMany(static method => method.Instructions.Strings).Distinct(StringComparer.Ordinal)
            .Where(value => !last.Holds(UnitQueryKind.StringLayout, value)).Order(StringComparer.Ordinal);
        foreach (var value in missing)
        {
            if (!earlier.TryGetValue(value, out var address))
            {
                address = ManagedTypeLayoutCompiler.Align(next, layout.ObjectReferenceAlignment);
                var bytes = _encoder.Encode(value, ledger.StringTypeId, layout);
                if (bytes.Length > ledger.EndAddress - address)
                    return CutoffFinding<EditedStrings>.Blocked("the room for the static data of edits is full");
                next = address + bytes.Length;
                segments.Add(new(address, ImmutableCollectionsMarshal.AsImmutableArray(bytes)));
                strings.Add(new([.. MemoryMarshal.Cast<char, ushort>(value.AsSpan())], address));
            }
            layouts.Add(value, new(address, value.Length, layout.ObjectHeaderSize + sizeof(int)));
        }
        return new EditedStrings(layouts.ToImmutable(), segments.ToImmutable(),
            ledger with { NextAddress = next, Strings = strings.ToImmutable() });
    }

    private static string Text(ImmutableArray<ushort> codeUnits) => new(MemoryMarshal.Cast<ushort, char>(codeUnits.AsSpan()));
}
