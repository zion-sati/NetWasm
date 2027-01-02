// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>The keys that <see cref="TypeRelationshipKeyResolver"/> has resolved. They depend on the definitions of the types alone.</summary>
internal sealed class TypeRelationshipKeyCache
{
    public ConcurrentDictionary<CliTypeIdentity, TypeRelationshipKeys> Keys { get; } = [];

    // Those of a type's hierarchy, without argument facts.
    public ConcurrentDictionary<CliTypeIdentity, TypeRelationshipKeys> Hierarchies { get; } = [];
}
