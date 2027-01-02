// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Types;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>
/// An instance field of a class whose layout is the runtime's own choice. A struct has no identity its field could be found
/// by, a class with a stated layout promises where the field is, and a pointer is no generic argument of what holds the value.
/// </summary>
internal sealed class BesideObjectFieldClassifier : IBesideObjectFieldClassifier
{
    private readonly IValueTypeBaseChecker _valueTypes;

    public BesideObjectFieldClassifier(IValueTypeBaseChecker valueTypes) =>
        _valueTypes = valueTypes ?? throw new ArgumentNullException(nameof(valueTypes));

    public bool Classify(MetadataReader reader, FieldDefinitionHandle field)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var definition = reader.GetFieldDefinition(field);
        if ((definition.Attributes & FieldAttributes.Static) != 0) return false;
        var type = reader.GetTypeDefinition(definition.GetDeclaringType());
        return (type.Attributes & TypeAttributes.LayoutMask) == TypeAttributes.AutoLayout && !_valueTypes.Check(reader, type.BaseType) &&
            StoredAs(reader.GetBlobReader(definition.Signature)) is not (SignatureTypeCode.Pointer or SignatureTypeCode.FunctionPointer);
    }

    // The field's type without its modifiers, such as volatile's.
    private static SignatureTypeCode StoredAs(BlobReader signature)
    {
        signature.ReadSignatureHeader();
        while (true)
        {
            var code = signature.ReadSignatureTypeCode();
            if (code is not (SignatureTypeCode.RequiredModifier or SignatureTypeCode.OptionalModifier)) return code;
            signature.ReadTypeHandle();
        }
    }
}
