// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.MethodLookups;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An object holds an instance field, or a table beside it does, an enum's members have a table of their own, and a lookup
// of its name finds it.
internal sealed class AddedFieldObstacleFinder(IAddedDefinitionReader definitions, INamedMemberLookupFinder lookups) : IAddedDefinitionObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly INamedMemberLookupFinder _lookups = lookups ?? throw new ArgumentNullException(nameof(lookups));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var added = _definitions.Read(request.Inputs.Changes, HandleKind.FieldDefinition).Select(metadata.Fields.GetField).ToArray();
        if (added.Length == 0) return null;
        if (added.FirstOrDefault(field => !field.IsStatic || metadata.Types.GetTypeDefinition(field.DeclaringType).IsEnum) is { } held)
            return $"{Name(held)} is new, and more than the code that names it has it";
        var names = added.Select(static field => field.Name).ToHashSet(StringComparer.Ordinal);
        return _lookups.Find(request.Metadata.Assemblies, new(MemberLookup.Field, names)) is { } asking
            ? $"{Name(added[0])} is new, and {asking.Name} may look a field up by a name an edit adds"
            : null;

        string Name(FieldDefinitionModel field) => $"{metadata.Symbols.Format(field.DeclaringType)}.{field.Name}";
    }
}
