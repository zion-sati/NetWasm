// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>The pairs a classifier sharing the memo has classified, as it classified them.</summary>
internal sealed class RememberedTypeRelationships(TypePairMemo relationships) : IRememberedTypeRelationships
{
    private readonly TypePairMemo _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));

    public bool TryRecall(CliTypeIdentity candidate, CliTypeIdentity target, out TypeRelationship relationship)
    {
        var remembered = _relationships.TryGet(candidate, target, out var characteristics);
        relationship = new((TypeRelationshipCharacteristics)characteristics);
        return remembered;
    }
}
