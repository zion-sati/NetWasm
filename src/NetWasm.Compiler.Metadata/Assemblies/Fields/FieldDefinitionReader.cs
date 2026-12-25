// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

internal sealed class FieldDefinitionReader : IFieldDefinitionReader
{
    private readonly ILiteralValueReader _literals;
    private readonly IFieldMarshallingReader _marshalling;

    public FieldDefinitionReader(ILiteralValueReader literals, IFieldMarshallingReader marshalling)
    {
        _literals = literals ?? throw new ArgumentNullException(nameof(literals));
        _marshalling = marshalling ?? throw new ArgumentNullException(nameof(marshalling));
    }

    public FieldDefinitionModel Read(AssemblyDefinitionTables tables, EntityKey declaringType, FieldDefinitionHandle handle)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var reader = tables.Reader;
        var field = reader.GetFieldDefinition(handle);
        var key = new EntityKey(tables.Identity, tables.Tokens.Of(handle));
        var type = field.DecodeSignature(tables.Signatures, genericContext: null);
        var access = field.Attributes & FieldAttributes.FieldAccessMask;
        var literal = tables.Constants.TryGetValue(key.MetadataToken, out var constant) ? _literals.Read(reader, constant, key) : null;
        var marshalling = _marshalling.Read(reader, field);
        return new FieldDefinitionModel(key, declaringType, tables.Names.Of(handle, reader.GetString(field.Name)), type,
            (field.Attributes & FieldAttributes.Static) != 0)
        {
            LiteralValue = literal,
            ExplicitOffset = field.GetOffset() is var offset && offset >= 0 ? offset : null,
            IsInitOnly = (field.Attributes & FieldAttributes.InitOnly) != 0,
            IsLiteral = (field.Attributes & FieldAttributes.Literal) != 0,
            MarshalAs = marshalling.Native,
            HasComplexMarshalAs = marshalling.IsComplex,
            MarshalAsSizeConst = marshalling.SizeConst,
            MarshalAsArraySubType = marshalling.ArraySubType,
            IsPrivate = access == FieldAttributes.Private,
            IsPublic = access == FieldAttributes.Public,
            IsBesideObject = tables.FieldsBesideObjects.Contains(key.MetadataToken),
        };
    }
}
