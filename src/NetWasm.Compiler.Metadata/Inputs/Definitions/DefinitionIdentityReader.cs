// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class DefinitionIdentityReader : IDefinitionIdentityReader
{
    private readonly IDefinitionEnumerator _definitions;
    private readonly IDefinitionShapeFingerprinter _shapes;
    private readonly ISignatureContentWriter _signatures;
    private readonly IEntityFingerprinterFactory _entities;

    public DefinitionIdentityReader(IDefinitionEnumerator definitions, IDefinitionShapeFingerprinter shapes,
        ISignatureContentWriter signatures, IEntityFingerprinterFactory entities)
    {
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
    }

    public IReadOnlyDictionary<int, ImageDefinition> Read(MetadataReader reader, IDefinitionNamer names)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(names);
        var hash = new ShapeHash(reader, _signatures, _entities.Create(reader, names, DefinitionNames.Image));
        var seen = new Dictionary<UInt128, int>();
        var identities = new Dictionary<int, ImageDefinition>();
        foreach (var definition in _definitions.Enumerate(reader))
        {
            var name = names.Name(definition);
            var alike = seen.GetValueOrDefault(name);
            seen[name] = alike + 1;
            identities.Add(MetadataTokens.GetToken(definition),
                new(new(new((ulong)(name >> 64), (ulong)name), alike), _shapes.Fingerprint(reader, definition, hash)));
        }
        return identities;
    }
}
