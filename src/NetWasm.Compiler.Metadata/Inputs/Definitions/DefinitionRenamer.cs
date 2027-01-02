// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class DefinitionRenamer : IDefinitionRenamer
{
    private readonly IGeneratedNameChooser _chooser;
    private readonly IDefinitionNameReader _names;
    private readonly IGenericDefinitionReader _generics;

    public DefinitionRenamer(IGeneratedNameChooser chooser, IDefinitionNameReader names, IGenericDefinitionReader generics)
    {
        _chooser = chooser ?? throw new ArgumentNullException(nameof(chooser));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _generics = generics ?? throw new ArgumentNullException(nameof(generics));
    }

    public DefinitionNames Rename(MetadataReader reader, IReadOnlyDictionary<int, string> keptNames, DefinitionTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(keptNames);
        ArgumentNullException.ThrowIfNull(tokens);
        var renamed = new Dictionary<int, string>();
        var members = new Dictionary<(TypeDefinitionHandle Type, string ImageName), string>();
        foreach (var definition in reader.TypeDefinitions.Select(static handle => (EntityHandle)handle)
                     .Concat(reader.MethodDefinitions.Select(static handle => (EntityHandle)handle))
                     .Concat(reader.FieldDefinitions.Select(static handle => (EntityHandle)handle)))
        {
            var (imageName, type) = _names.Read(reader, definition);
            if (!imageName.StartsWith('<')) continue;
            var imageToken = MetadataTokens.GetToken(definition);
            var name = keptNames.GetValueOrDefault(imageToken) ?? _chooser.Choose(reader, definition, tokens);
            if (name == imageName) continue;
            renamed.Add(imageToken, name);
            if (definition.Kind != HandleKind.TypeDefinition) members.Add((type, imageName), name);
        }
        if (members.Count == 0) return new(renamed);
        foreach (var handle in reader.MemberReferences)
        {
            var reference = reader.GetMemberReference(handle);
            if (reference.Parent.Kind == HandleKind.TypeSpecification &&
                _generics.Read(reader, (TypeSpecificationHandle)reference.Parent) is { Kind: HandleKind.TypeDefinition } type &&
                members.TryGetValue(((TypeDefinitionHandle)type, reader.GetString(reference.Name)), out var name))
            {
                renamed.Add(MetadataTokens.GetToken(handle), name);
            }
        }
        return new(renamed);
    }
}
