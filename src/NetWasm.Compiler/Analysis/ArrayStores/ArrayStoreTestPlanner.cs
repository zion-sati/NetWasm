// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ArrayStores;

namespace NetWasm.Compiler.Analysis.ArrayStores;

internal sealed class ArrayStoreTestPlanner(
    ITypeRelationshipClassifier relationships, ITypeRelationshipKeyResolver relationshipKeys) : IArrayStoreTestPlanner
{
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeRelationshipKeyResolver _relationshipKeys =
        relationshipKeys ?? throw new ArgumentNullException(nameof(relationshipKeys));

    public ImmutableArray<ArrayStoreTest> Plan(IEnumerable<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(allocatedTypes);
        CliTypeIdentity[] allocated = [.. allocatedTypes.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal)];
        var candidates = new AssignableCandidateIndex<CliTypeIdentity>(allocated, static type => type, _relationshipKeys);
        return
        [
            .. allocated.Where(static type => type is
                {
                    Shape: CliTypeShape.SzArray,
                    ElementType: { IsValueType: false, CanonicalName: not "primitive:object" },
                })
                .Select(static array => array.ElementType!)
                .Select(element => new ArrayStoreTest(element,
                    [.. candidates.Candidates(element).Where(type => !type.IsValueType && !type.Equals(element) &&
                        _relationships.Classify(type, element).IsAssignmentCompatible)]))
                .Where(static test => !test.StoredTypes.IsEmpty),
        ];
    }
}
