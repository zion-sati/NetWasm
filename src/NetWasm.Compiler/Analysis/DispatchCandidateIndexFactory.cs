// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis;

// The index recalls the pairs `remembered` knows on the indexing thread (DispatchCandidateIndex.Assignable); without it,
// every pair is classified.
internal sealed class DispatchCandidateIndexFactory(
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    IRememberedTypeRelationships? remembered = null) : IDispatchCandidateIndexFactory
{
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeRelationshipKeyResolver _relationshipKeys =
        relationshipKeys ?? throw new ArgumentNullException(nameof(relationshipKeys));

    public IDispatchCandidateIndex Create() =>
        new DispatchCandidateIndex(_relationships, _relationshipKeys, remembered);
}
