// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata;

/// <summary>
/// The names the compiler knows an assembly's types, fields and methods by: those of its image, or, for an edited assembly
/// that a running program is patched from, those the program was compiled with. The C# compiler numbers what it makes of
/// lambdas, local functions, iterators and async methods by the place of their method, so an edit renames them.
/// </summary>
public sealed record DefinitionNames
{
    private readonly FrozenDictionary<int, string> _byImageToken;

    // Only the definitions, and the references to their members, whose name is not the image's.
    public DefinitionNames(IReadOnlyDictionary<int, string> byImageToken)
    {
        ArgumentNullException.ThrowIfNull(byImageToken);
        _byImageToken = byImageToken.ToFrozenDictionary();
    }

    public static DefinitionNames Image { get; } = new(new Dictionary<int, string>());

    // Whether every definition has its image's name.
    public bool AreImages => _byImageToken.Count == 0;

    public bool Equals(DefinitionNames? other) => other is not null && _byImageToken.Count == other._byImageToken.Count &&
        _byImageToken.All(name => other._byImageToken.TryGetValue(name.Key, out var found) && found == name.Value);

    public override int GetHashCode() => _byImageToken.Count;

    public string Of(EntityHandle handle, string imageName) =>
        _byImageToken.TryGetValue(MetadataTokens.GetToken(handle), out var name) ? name : imageName;
}
