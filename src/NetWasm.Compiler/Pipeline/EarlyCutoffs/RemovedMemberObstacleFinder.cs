// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// No code of the edited program names a member that the edit removed, but the running program has a table of an enum's names. A member
// that is looked up by its name is LookedUpMemberObstacleFinder's.
internal sealed class RemovedMemberObstacleFinder : IRemovedMemberObstacleFinder
{
    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var shown = request.Inputs.Changes.Assemblies.SelectMany(assembly =>
        {
            // Nothing shows a member of a type that is gone too.
            var gone = assembly.Removed.Select(static definition => definition.Token).ToHashSet();
            return assembly.Removed.Where(definition => !gone.Contains(definition.Owner) && (TableIndex)(definition.Token >> 24) == TableIndex.Field
                && metadata.Types.GetTypeDefinition(new(new AssemblyIdentity(assembly.Name), definition.Owner)).IsEnum);
        }).FirstOrDefault();
        return shown is null ? null : $"{shown} was removed, and the app can still show its name";
    }
}
