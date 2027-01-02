// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An enum that an edit adds or changes has its names and values in a table of its own, as in a full compile. In the list of the program's
// enums a changed one keeps its place, and an added one is at the end.
internal sealed class EnumTablePlacer(IAppendedTypePlacer types, IChangedEnumReader changed, IAddedStringPlacer strings, IStaticDataAllocatorFactory allocators,
    IEnumMetadataBuilderFactory tables, IEnumListJoiner joiner) : IAppendedTypePlacer
{
    // What code of the program or of a later edit may ask of any enum.
    private const EnumMetadataPayload Everything = EnumMetadataPayload.Values | EnumMetadataPayload.Names | EnumMetadataPayload.RuntimeDescriptor;

    private readonly IAppendedTypePlacer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IChangedEnumReader _changed = changed ?? throw new ArgumentNullException(nameof(changed));
    private readonly IAddedStringPlacer _strings = strings ?? throw new ArgumentNullException(nameof(strings));
    private readonly IStaticDataAllocatorFactory _allocators = allocators ?? throw new ArgumentNullException(nameof(allocators));
    private readonly IEnumMetadataBuilderFactory _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly IEnumListJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));

    public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!_types.Place(request, kept, written, metadata).Holds(out var placed, out var obstacle)) return Blocked(obstacle);
        if (placed.Facts.PatchLedger is not { } ledger) return placed;
        // Placing types adds to a ledger and never starts one.
        var added = ledger.Types.Skip(kept.Facts.PatchLedger!.Types.Length).Where(static type => type.Identity.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation)
            .Select(type => (Type: type, Definition: metadata.TypeDefinitions.ResolveTypeIdentity(type.Identity))).Where(static type => type.Definition.IsEnum).ToArray();
        var edited = _changed.Read(request, metadata);
        if (added.Length == 0 && edited.Count == 0) return placed;
        var last = placed.Units.Answers;
        // Without a list no code of the program asks about enums.
        if (!last.Holds(UnitQueryKind.EnumMetadata, "")) return placed;
        var list = last.Get<ImmutableArray<EnumMetadataLayout>>(UnitQueryKind.EnumMetadata, "");
        PendingEnumMetadata[] enums =
        [
            .. list.Where(held => edited.Contains(held.Type)).Select(held => Pending(metadata.Types.GetTypeDefinition(held.Type), held.EnumType, held.TypeId.Value, held.IsOpenDefinition)),
            .. added.Select(static type => Pending(type.Definition, type.Type.Identity, type.Type.TypeId, isOpen: false)),
        ];
        if (enums.Length == 0) return placed;
        var names = enums.SelectMany(static type => type.Members).Select(static member => member.Name).Distinct(StringComparer.Ordinal).ToArray();
        if (!_strings.Place(names, ledger, last, request.Options.Target).Holds(out var texts, out var full)) return Blocked(full);
        var state = new ManagedStaticDataBuildState { Space = new(texts.Ledger.NextAddress) };
        foreach (var name in names) state.Strings.Add(name, texts.Layouts.TryGetValue(name, out var text) ? text : last.Get<StringLayout>(UnitQueryKind.StringLayout, name));
        foreach (var pending in enums) state.PendingEnumMetadata.Add(pending.EnumType, pending);
        _tables.Create(state, _allocators.Create(state.Space), WasmTargetLayout.For(request.Options.Target)).Build();
        if (state.Space.Next > ledger.EndAddress) return Blocked("the room for the static data of edits is full");
        var tables = state.EnumMetadata.ToDictionary(static table => table.TypeId.Value);
        ImmutableArray<EnumMetadataLayout> joined = [.. list.Select(held => tables.GetValueOrDefault(held.TypeId.Value, held)), .. added.Select(type => tables[type.Type.TypeId])];
        var answer = AppendedLayout.Of(UnitQueryKind.EnumMetadata, "", joined);
        var plans = _joiner.Join(placed.Plans, answer);
        var data = placed.AppendedTypes ?? new([], [], []);
        return placed with
        {
            Plans = plans,
            Units = new(placed.Units.Loaded, new(() => last.With(plans.Layouts))),
            Facts = placed.Facts with { PatchLedger = texts.Ledger with { NextAddress = state.Space.Next, Enums = answer } },
            AppendedTypes = data with { Data = [.. data.Data, .. texts.Added, .. state.Segments] },
        };
    }

    private static PendingEnumMetadata Pending(TypeDefinitionModel definition, CliTypeIdentity type, int typeId, bool isOpen) =>
        new(definition.Key, type, typeId, definition.EnumUnderlyingType, definition.IsFlagsEnum, isOpen, definition.EnumMembers, Everything);

    private static CutoffFinding<KeptCompilation> Blocked(string obstacle) => CutoffFinding<KeptCompilation>.Blocked(obstacle);
}
