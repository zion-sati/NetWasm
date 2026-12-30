// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// What a page is told of a [JSExport] says which of its strings and objects may be null. The last compile wrote that, from the annotations of the method and of
// the types around it.
internal sealed class ReannotatedExportObstacleFinder : IAddedDefinitionObstacleFinder
{
    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        foreach (var assembly in request.Inputs.Changes.Assemblies.Where(static assembly => !assembly.Reannotated.IsEmpty))
        {
            var moved = assembly.Reannotated.ToHashSet();
            if (request.Metadata.Methods.FirstOrDefault(method => method.JSExport is not null && method.Key.Assembly.Name == assembly.Name && Concerns(method)) is { } export)
                return $"the nullability annotations of {metadata.Symbols.Format(export)} moved, and JavaScript calls it";

            bool Concerns(MethodDefinitionModel method)
            {
                if (moved.Contains(method.Key.MetadataToken)) return true;
                for (EntityKey? type = method.DeclaringType; type is { } around; type = metadata.Types.GetTypeDefinition(around).DeclaringType)
                    if (moved.Contains(around.MetadataToken)) return true;
                return false;
            }
        }
        return null;
    }
}
