// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An object holds an instance field, unless its value is beside the object, and an enum's members have a table of their own. One
// that is looked up by its name is LookedUpMemberObstacleFinder's.
internal sealed class AddedFieldObstacleFinder(IAddedDefinitionReader definitions) : IAddedDefinitionObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // A new type has its fields from the start. A type that an edit took away and this one brings back is not new: the program may have
        // objects of it.
        var types = _definitions.Read(request.Inputs.Changes, HandleKind.TypeDefinition).ToHashSet();
        return _definitions.Read(request.Inputs.Changes, HandleKind.FieldDefinition).Select(metadata.Fields.GetField)
            .FirstOrDefault(field => !types.Contains(field.DeclaringType) && (!field.IsStatic && !field.IsBesideObject || metadata.Types.GetTypeDefinition(field.DeclaringType).IsEnum)) is { } held
                ? $"{metadata.Symbols.Format(held.DeclaringType)}.{held.Name} is new, and more than the code that names it has it"
                : null;
    }
}
