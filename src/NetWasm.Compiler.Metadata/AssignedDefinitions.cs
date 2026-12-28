// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;

namespace NetWasm.Compiler.Metadata;

/// <summary>The tokens and names the compiler knows an assembly's definitions by.</summary>
public sealed record AssignedDefinitions(DefinitionTokens Tokens, DefinitionNames Names)
{
    // The tokens of the fields an edit added to classes a running program has.
    public FrozenSet<int> FieldsBesideObjects { get; init; } = FrozenSet<int>.Empty;

    public bool Equals(AssignedDefinitions? other) => other is not null && Tokens.Equals(other.Tokens) && Names.Equals(other.Names) &&
        FieldsBesideObjects.SetEquals(other.FieldsBesideObjects);

    public override int GetHashCode() => HashCode.Combine(Tokens, Names, FieldsBesideObjects.Count);

    public static AssignedDefinitions Image { get; } = new(DefinitionTokens.Image, DefinitionNames.Image);
}
