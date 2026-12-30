// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RemainingTypes;

// The tables of a compilation with remaining types are those of the one without them, and the remaining types beside.
internal sealed class RemainingTypeMaterializationFactory(IMetadataCompilationMaterializationFactory edited) : IMetadataCompilationMaterializationFactory
{
    private readonly IMetadataCompilationMaterializationFactory _edited = edited ?? throw new ArgumentNullException(nameof(edited));
    private readonly ConditionalWeakTable<MetadataCompilationSnapshot, MetadataCompilationMaterialization> _made = new();

    public MetadataCompilationMaterialization Create(MetadataCompilationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Remaining is null ? _edited.Create(snapshot) : _made.GetValue(snapshot, joined => Make(joined.Remaining!));
    }

    private MetadataCompilationMaterialization Make(RemainingDefinitions remaining)
    {
        var tables = _edited.Create(remaining.Edited);
        var types = remaining.Sources.SelectMany(static source => source.Types.Select(type => (source.File, Type: source.File.Types[type]))).ToArray();
        var fields = types.SelectMany(static of => of.File.Fields.Values.Where(field => field.DeclaringType == of.Type.Key).Select(field => (of.File, Field: field))).ToArray();
        var methods = types.SelectMany(static of => of.File.Methods.Values.Where(method => method.DeclaringType == of.Type.Key).Select(method => (of.File, Method: method))).ToArray();
        return tables with
        {
            Types = tables.Types.And(types.Select(static of => of.Type), static type => type.Key),
            Fields = tables.Fields.And(fields.Select(static of => of.Field), static field => field.Key),
            Methods = tables.Methods.And(methods.Select(static of => of.Method), static method => method.Key),
            // Not by the full name alone: no code finds one of them that way any more.
            TypesByName = tables.TypesByName.And(types.Select(static of => of.Type)),
            OlderSources = types.Select(static of => (of.Type.Key, of.File)).Concat(fields.Select(static of => (of.Field.Key, of.File))).Concat(methods.Select(static of => (of.Method.Key, of.File)))
                .ToFrozenDictionary(static of => of.Key, static of => of.File.Metadata),
        };
    }
}
