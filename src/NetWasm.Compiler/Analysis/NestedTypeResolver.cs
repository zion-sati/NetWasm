// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface INestedTypeResolver
{
    // The types declared directly inside the type.
    ImmutableArray<EntityKey> NestedIn(EntityKey type);
}

// Indexes the program's types by the type they are declared in, once, when first asked.
internal sealed class NestedTypeResolver : INestedTypeResolver
{
    private readonly Lazy<ILookup<EntityKey, EntityKey>> _nested;

    public NestedTypeResolver(IEnumerable<TypeDefinitionModel> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        _nested = new(() => types
            .Where(static type => type.DeclaringType is not null)
            .ToLookup(static type => type.DeclaringType!.Value, static type => type.Key));
    }

    public ImmutableArray<EntityKey> NestedIn(EntityKey type) => [.. _nested.Value[type]];
}
