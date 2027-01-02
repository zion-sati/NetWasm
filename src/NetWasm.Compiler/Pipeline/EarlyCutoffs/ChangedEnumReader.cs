// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A member whose value changes is another shape of the enum, and starts the app again.
internal sealed class ChangedEnumReader : IChangedEnumReader
{
    public IReadOnlySet<EntityKey> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        return request.Inputs.Changes.Assemblies.SelectMany(assembly => Owners(assembly, metadata)).Where(owner => metadata.Types.GetTypeDefinition(owner).IsEnum).ToImmutableHashSet();
    }

    // The types that the last build had, or an earlier one whose numbers the program has still, and that are there. One that is back may lack
    // a member it had, but the field for its value is back with it.
    private static IEnumerable<EntityKey> Owners(AssemblyInputDelta assembly, ProgramMetadataServices metadata)
    {
        var name = new AssemblyIdentity(assembly.Name);
        var absent = assembly.Added.Concat(assembly.Removed.Select(static definition => definition.Token)).ToHashSet();
        return assembly.Added.Concat(assembly.Returned).Where(static token => Is(token, HandleKind.FieldDefinition)).Select(token => metadata.Fields.GetField(new(name, token)).DeclaringType)
            .Concat(assembly.Removed.Where(static definition => Is(definition.Token, HandleKind.FieldDefinition)).Select(definition => new EntityKey(name, definition.Owner)))
            .Where(owner => !absent.Contains(owner.MetadataToken));
    }

    private static bool Is(int token, HandleKind kind) => MetadataTokens.EntityHandle(token).Kind == kind;
}
