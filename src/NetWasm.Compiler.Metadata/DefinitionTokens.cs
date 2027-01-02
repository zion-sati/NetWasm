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
/// The tokens the compiler knows an assembly's types, fields, methods, properties and events by: those of its image, or, for
/// an edited assembly that a running program is patched from, those the program was compiled with, whatever rows the edit
/// moved the definitions to. Every token of the image is translated where it is read; references and signatures have the
/// image's always.
/// </summary>
public sealed record DefinitionTokens
{
    private readonly FrozenDictionary<int, int>? _byImageToken;
    private readonly FrozenDictionary<int, int>? _imageTokens;

    private DefinitionTokens()
    {
    }

    // Names every definition of the image, as one left out could not be told from another's token.
    public DefinitionTokens(IReadOnlyDictionary<int, int> byImageToken)
    {
        ArgumentNullException.ThrowIfNull(byImageToken);
        _byImageToken = byImageToken.ToFrozenDictionary();
        _imageTokens = byImageToken.ToFrozenDictionary(static pair => pair.Value, static pair => pair.Key);
    }

    public static DefinitionTokens Image { get; } = new();

    // Whether every definition has its image's token.
    public bool AreImages => _byImageToken is null;

    public int Of(EntityHandle handle) => OfImage(MetadataTokens.GetToken(handle));

    public int OfImage(int imageToken) => _byImageToken is null || !NamesDefinition(imageToken)
        ? imageToken
        : _byImageToken.TryGetValue(imageToken, out var token) ? token : throw Unknown(imageToken);

    public EntityHandle Handle(int token) => MetadataTokens.EntityHandle(InImage(token));

    public int InImage(int token) => _imageTokens is null || !NamesDefinition(token)
        ? token
        : _imageTokens.TryGetValue(token, out var imageToken) ? imageToken : throw Unknown(token);

    public bool Equals(DefinitionTokens? other) => other is not null && (AreImages || other.AreImages
        ? AreImages == other.AreImages
        : _byImageToken!.Count == other._byImageToken!.Count &&
            _byImageToken.All(token => other._byImageToken.TryGetValue(token.Key, out var found) && found == token.Value));

    public override int GetHashCode() => _byImageToken?.Count ?? 0;

    private static bool NamesDefinition(int token) => (TableIndex)((uint)token >> 24) is
        TableIndex.TypeDef or TableIndex.Field or TableIndex.MethodDef or TableIndex.Property or TableIndex.Event;

    private static ArgumentException Unknown(int token) => new($"No definition of the assembly has token 0x{token:x8}.", nameof(token));
}
