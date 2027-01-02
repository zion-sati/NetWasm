// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The program's code still runs it at the first access to one of its type's fields.
internal sealed class LostStaticConstructorObstacleFinder : IAddedDefinitionObstacleFinder
{
    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // An assembly with the last compile's own detail lost nothing. The program has methods by the hundred thousand: one walk for all others.
        var kept = request.Inputs.Previous.Assemblies.Select(static assembly => assembly.Detail).ToHashSet<object?>(ReferenceEqualityComparer.Instance);
        var changed = request.Inputs.Current.Assemblies.Where(assembly => assembly.Detail is not null && !kept.Contains(assembly.Detail))
            .ToDictionary(static assembly => assembly.Name, static assembly => assembly.Detail!.Bodies, StringComparer.Ordinal);
        if (changed.Count == 0) return null;
        var lost = request.Inputs.Previous.Contributions
            .Where(method => changed.TryGetValue(method.Value.Assembly, out var bodies) && !bodies.ContainsKey(method.Value.Token))
            .Select(static method => method.Key).Where(static name => name.Contains("::.cctor", StringComparison.Ordinal)).Min(StringComparer.Ordinal);
        return lost is null ? null : $"{lost} is gone";
    }
}
