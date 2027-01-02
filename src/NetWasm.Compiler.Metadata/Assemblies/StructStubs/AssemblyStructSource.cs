// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// By identity, as a P/Invoke's signature names them.
internal sealed class AssemblyStructSource : IAssemblyStructSource
{
    private readonly AssemblyDefinitions _definitions;
    private readonly Lazy<Dictionary<string, int>> _tokens;

    public AssemblyStructSource(AssemblyDefinitions definitions)
    {
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _tokens = new(() => definitions.Types
            .Where(pair => pair.Value.IsValueType || pair.Value.IsDelegate)
            .ToDictionary(
                pair => definitions.Signatures.GetTypeFromDefinition(definitions.Reader,
                    (TypeDefinitionHandle)definitions.Tokens.Handle(pair.Key),
                    (byte)(pair.Value.IsValueType ? SignatureTypeKind.ValueType : SignatureTypeKind.Class)).CanonicalName,
                pair => pair.Key,
                StringComparer.Ordinal));
    }

    public bool Missed { get; set; }

    public (TypeDefinitionModel Definition, ImmutableArray<FieldDefinitionModel> Fields)? Describe(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!_tokens.Value.TryGetValue(type.CanonicalName, out var token))
        {
            Missed = true;
            return null;
        }
        var definition = _definitions.Types[token];
        return (definition, [.. definition.Fields.Select(key => _definitions.Fields[key.MetadataToken]).Where(field => !field.IsStatic)]);
    }
}
