// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The one type the program allocates that each static type admits, where there is only one. A type's sole allocated type
// classifies it against the allocated types until two are assignable to it, which took 126 s of the issue-253 three-app's
// O0 analysis on one thread, so the types are answered side by side, each against only the allocated types its
// relationship key admits: against every one, a type few are assignable to took 80 s of CPU over that analysis's
// reduction rounds.
internal sealed class SoleAllocatedTypeResolver(
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys) : ISoleAllocatedTypeResolver
{
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeRelationshipKeyResolver _relationshipKeys =
        relationshipKeys ?? throw new ArgumentNullException(nameof(relationshipKeys));

    public ImmutableArray<CliTypeIdentity?> Resolve(ReachableProgram program, ImmutableArray<CliTypeIdentity> types)
    {
        ArgumentNullException.ThrowIfNull(program);
        var allocated = new AssignableCandidateIndex<CliTypeIdentity>(
            program.AllocatedTypes.Concat(program.UninitializedObjectTypes)
                .DistinctBy(type => type.CanonicalName, StringComparer.Ordinal).ToArray(),
            type => type, _relationshipKeys);
        return [.. OrderedParallel.Map(types.Length, position => Sole(types[position], allocated))];
    }

    // The one allocated type a static type admits, if only one.
    private CliTypeIdentity? Sole(CliTypeIdentity type, AssignableCandidateIndex<CliTypeIdentity> allocated)
    {
        // A boxed value type counts as allocated: an interface, Object, ValueType or Enum holder can hold one.
        var admitted = allocated.Candidates(type).Where(candidate =>
            _relationships.Classify(candidate, type).IsAssignmentCompatible).Take(2).ToArray();
        // A shared array's GetType answers its element's array type, not the shared type's.
        return admitted.Length == 1 && !SharedArrayShapes.IsShared(admitted[0]) ? admitted[0] : null;
    }
}
