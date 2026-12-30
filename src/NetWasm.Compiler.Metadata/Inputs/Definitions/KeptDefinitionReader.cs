// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class KeptDefinitionReader : IKeptDefinitionReader
{
    private readonly IOrdinalOwnerFinderFactory _owners;
    private readonly IImageDefinitionReader _definitions;
    private readonly IDefinitionNameReader _names;
    private readonly IObjectFieldFingerprinter _objectFields;

    public KeptDefinitionReader(IOrdinalOwnerFinderFactory owners, IImageDefinitionReader definitions, IDefinitionNameReader names,
        IObjectFieldFingerprinter objectFields)
    {
        _owners = owners ?? throw new ArgumentNullException(nameof(owners));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _objectFields = objectFields ?? throw new ArgumentNullException(nameof(objectFields));
    }

    public FrozenDictionary<DefinitionIdentity, KeptDefinition> Read(ManagedAssembly assembly, AssemblyInputDetail? last)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        // A compile by its image's tokens starts anew: the last one's may name other definitions now.
        var kept = last is null || assembly.Tokens.AreImages
            ? new Dictionary<DefinitionIdentity, KeptDefinition>()
            : last.Definitions.ToDictionary(static known => known.Key, static known => known.Value with { IsGone = true });
        foreach (var (imageToken, definition) in _definitions.Read(assembly.Reader,
            _owners.Create(assembly.PortableExecutableReader, assembly.Reader)))
        {
            var handle = MetadataTokens.EntityHandle(imageToken);
            var (written, type) = _names.Read(assembly.Reader, handle);
            var token = assembly.Tokens.OfImage(imageToken);
            kept[definition.Identity] = new(token, assembly.Names.Of(handle, written),
                _objectFields.Fingerprint(assembly, handle, definition.Shape.Shape))
            {
                Annotations = definition.Shape.Annotations,
                Owner = assembly.Tokens.OfImage(MetadataTokens.GetToken(type)),
                IsVirtual = assembly.Methods.TryGetValue(token, out var method) && method.IsVirtual,
                IsBesideObject = assembly.Fields.TryGetValue(token, out var field) && field.IsBesideObject,
            };
        }
        return kept.ToFrozenDictionary();
    }
}
