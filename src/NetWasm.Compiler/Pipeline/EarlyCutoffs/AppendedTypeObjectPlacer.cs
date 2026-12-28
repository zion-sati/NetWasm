// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypeObjectPlacer(ITypeFinderFactory finders, ITypeObjectEncoder encoder, ITypeObjectRunFinder runs) : IAppendedTypeObjectPlacer
{
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));
    private readonly ITypeObjectEncoder _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
    private readonly ITypeObjectRunFinder _runs = runs ?? throw new ArgumentNullException(nameof(runs));

    public CutoffFinding<AppendedTypeObjects> Place(ImmutableArray<AppendedType> added, PatchLedger ledger, UnitAnswers last,
        MetadataCompilationSnapshot metadata, WasmTarget target)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(metadata);
        var facade = UnitQueryKeys.Of(_finders.Create(metadata).FindType(RuntimeTypeObjects.ClassName, "typeof or GetType").Key);
        // Such a program calls neither.
        if (!last.Holds(UnitQueryKind.ObjectLayoutOfDefinition, facade))
            return new AppendedTypeObjects(ledger with { Types = [.. ledger.Types, .. added] }, added, [], []);
        var layout = WasmTargetLayout.For(target);
        var type = last.Get<ObjectLayout>(UnitQueryKind.ObjectLayoutOfDefinition, facade);
        var objects = added.Select(one => _encoder.Encode(type, one.TypeId, layout)).ToArray();
        var (first, size) = (ManagedTypeLayoutCompiler.Align(ledger.NextAddress, layout.ObjectReferenceAlignment), objects[0].Length);
        var end = first + (long)size * objects.Length;
        if (end > ledger.EndAddress) return CutoffFinding<AppendedTypeObjects>.Blocked("the room for the static data of edits is full");
        ImmutableArray<AppendedType> placed = [.. added.Select((one, position) => At(one, first + position * size))];
        var types = ledger.Types.AddRange(placed);
        return new AppendedTypeObjects(ledger with { NextAddress = (int)end, Types = types }, placed, [new(first, [.. objects.SelectMany(static bytes => bytes)])],
            _runs.Find(types.Select(static one => one.TypeObject).OfType<int>(), size));
    }

    private static AppendedType At(AppendedType type, int address) => type with
    {
        TypeObject = address,
        Layouts = type.Layouts.Add(AppendedLayout.Of(UnitQueryKind.TypeObjectAddress, type.Identity.CanonicalName,
            new UnitLookup<ProgramNumber>(true, new(ProgramNumberKind.TypeObject, address)))),
    };
}
