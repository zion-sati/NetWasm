// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// Without a cast, a reference read from such a field goes on only as a type its field's type is assignable to. So the
// declarations say which types to doubt, whichever way the reference was passed. They are read once, when first asked.
internal sealed class RetypedReferenceClassifier : IRetypedReferenceClassifier
{
    private readonly ITypeRelationshipClassifier _relationships;
    private readonly Lazy<ImmutableArray<ImmutableArray<CliTypeIdentity>>> _shared;
    private readonly ConcurrentDictionary<CliTypeIdentity, bool> _known = [];

    public RetypedReferenceClassifier(
        ImmutableArray<TypeDefinitionModel> declared,
        ITypeIdentityResolver identities,
        IPlacedReferenceReader placedReferences,
        ITypeRelationshipClassifier relationships)
    {
        ArgumentNullException.ThrowIfNull(identities);
        ArgumentNullException.ThrowIfNull(placedReferences);
        _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
        _shared = new(() => [.. declared.SelectMany(type => Shared(type, identities, placedReferences))]);
    }

    public bool MayHoldAnother(CliTypeIdentity declared)
    {
        ArgumentNullException.ThrowIfNull(declared);
        return !_shared.Value.IsEmpty && _known.GetOrAdd(declared, static (type, classifier) => classifier.Doubts(type), this);
    }

    // One field's type is assignable to it, and another's at the same address is not.
    private bool Doubts(CliTypeIdentity type) => _shared.Value.Any(address =>
        address.Any(field => IsAssignable(field, type)) && address.Any(field => !IsAssignable(field, type)));

    private bool IsAssignable(CliTypeIdentity from, CliTypeIdentity to) =>
        _relationships.Classify(from, to).Characteristics is not TypeRelationshipCharacteristics.None;

    // The types of the reference fields at each address of a type that has fields of several there. A generic type can't have
    // explicit layout, and a type whose layout can't be resolved is none a program can use.
    private static IEnumerable<ImmutableArray<CliTypeIdentity>> Shared(TypeDefinitionModel type, ITypeIdentityResolver identities,
        IPlacedReferenceReader placedReferences)
    {
        if (type.LayoutKind != CliTypeLayoutKind.Explicit || type.GenericArity != 0) return [];
        try
        {
            return placedReferences.Read(identities.GetTypeIdentity(type.Key)).Where(static address => address.Type is null)
                .Select(static address => address.References.Select(static reference => reference.Type).Distinct().ToImmutableArray());
        }
        catch (CompilerException)
        {
            return [];
        }
    }
}
