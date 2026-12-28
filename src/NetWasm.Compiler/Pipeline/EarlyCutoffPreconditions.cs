// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

// What the early cutoff needs before the edited methods' contributions matter: an earlier compile, only method bodies
// changed or methods and fields were added, and method-local analysis.
internal sealed class EarlyCutoffPreconditions : IEarlyCutoffPreconditions
{
    public string? Unmet(CompilationInputObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        if (observation.Previous.Assemblies.IsEmpty)
            return "no earlier compile";
        // Only a hot-reload build tells added definitions from a changed shape.
        if (observation.Changes.Assemblies.FirstOrDefault(static assembly => assembly.Change == AssemblyInputChange.Reannotated) is { } moved)
            return $"nullability annotations moved in {moved.Name}";
        if (observation.Changes.Removed != 0 || !observation.Changes.Assemblies.All(static assembly =>
            assembly.Change is AssemblyInputChange.Unchanged or AssemblyInputChange.BodiesChanged or AssemblyInputChange.Extended))
        {
            return "an assembly was added, removed or changed shape";
        }
        if (observation.Changes.Assemblies.FirstOrDefault(static assembly => assembly.Added.Any(static token =>
            MetadataTokens.EntityHandle(token).Kind is not (HandleKind.MethodDefinition or HandleKind.FieldDefinition))) is { } gained)
        {
            return $"{gained.Name} has a new type, property or event";
        }
        if (!observation.MethodLocalAnalysis)
            return "managed optimizations analyze across methods";
        return null;
    }
}
