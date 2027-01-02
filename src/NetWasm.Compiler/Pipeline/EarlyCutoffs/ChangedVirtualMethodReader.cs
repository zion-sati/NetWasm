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

// A class that is new has its own way (AddedTypeReader). One that is back is not new: its objects have been there all the time, and an edit
// may have changed what they answer before the class went.
internal sealed class ChangedVirtualMethodReader : IChangedVirtualMethodReader
{
    public ImmutableArray<ChangedVirtualMethod> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        return [.. request.Inputs.Changes.Assemblies.SelectMany(assembly => Given(assembly, metadata).Concat(Taken(assembly)))];
    }

    private static IEnumerable<ChangedVirtualMethod> Given(AssemblyInputDelta assembly, ProgramMetadataServices metadata)
    {
        var added = assembly.Added.ToHashSet();
        return assembly.Added.Concat(assembly.Returned).Where(static token => MetadataTokens.EntityHandle(token).Kind == HandleKind.MethodDefinition)
            .Select(token => metadata.Methods.GetMethod(new EntityKey(new(assembly.Name), token)))
            .Where(method => method.IsVirtual && !added.Contains(method.DeclaringType.MetadataToken)).Select(static method => new ChangedVirtualMethod(method.DeclaringType, method.Name));
    }

    private static IEnumerable<ChangedVirtualMethod> Taken(AssemblyInputDelta assembly)
    {
        var gone = assembly.Removed.Select(static definition => definition.Token).ToHashSet();
        return assembly.Removed.Where(definition => definition.IsVirtual && !gone.Contains(definition.Owner))
            .Select(definition => new ChangedVirtualMethod(new(new(assembly.Name), definition.Owner), definition.Name));
    }
}
