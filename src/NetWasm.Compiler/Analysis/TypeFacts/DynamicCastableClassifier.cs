// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal sealed class DynamicCastableClassifier(
    ITypeFinder types,
    ITypeIdentityResolver identities,
    ITypeRelationshipClassifier relationships) : IDynamicCastableClassifier
{
    internal const string CastableType = "System.Runtime.InteropServices.IDynamicInterfaceCastable";

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeIdentityResolver _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));

    public bool IsCastable(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var castable = _types.FindType(CastableType, "a cast that an object can answer itself");
        return _relationships.Classify(type, _identities.GetTypeIdentity(castable.Key)).IsAssignmentCompatible;
    }
}
