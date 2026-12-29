// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A field that gets another type is another field: the edit removes one and adds one. No value of the old one fits, and the static
// constructor that would give the new one its value has run for the old one. An instance field is part of its objects' layout, and a
// constant's value is in the code that reads it. What the C# compiler caches in a field of its own, such as a lambda without captures,
// the code that reads the field makes when it finds none.
internal sealed class ReplacedFieldObstacleFinder : IReplacedFieldObstacleFinder
{
    private const string OfProperty = ">k__BackingField";

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var replaced = request.Inputs.Changes.Assemblies.Where(static assembly => !assembly.Removed.IsEmpty).SelectMany(assembly =>
        {
            var fields = assembly.Added.Concat(assembly.Returned).Where(static token => (TableIndex)(token >> 24) == TableIndex.Field)
                .Select(token => metadata.Fields.GetField(new(new(assembly.Name), token)))
                .Where(static field => field is { IsStatic: true, IsLiteral: false } && !IsCache(field.Name))
                .Select(static field => (field.DeclaringType.MetadataToken, field.Name)).ToHashSet();
            return assembly.Removed.Where(definition => (TableIndex)(definition.Token >> 24) == TableIndex.Field && fields.Contains((definition.Owner, definition.Name)));
        }).FirstOrDefault();
        return replaced is null ? null : $"{replaced with { Name = InSource(replaced.Name) }} is declared in another way now, and the app has it as it was";
    }

    // No name of a source starts so. The field behind a property has the property's value.
    private static bool IsCache(string field) => field.StartsWith('<') && !field.EndsWith(OfProperty, StringComparison.Ordinal);

    private static string InSource(string field) => field.EndsWith(OfProperty, StringComparison.Ordinal) ? field[1..^OfProperty.Length] : field;
}
