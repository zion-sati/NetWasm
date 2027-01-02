// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal sealed class GenericDefinitionReader : IGenericDefinitionReader
{
    public EntityHandle Read(MetadataReader reader, TypeSpecificationHandle specification)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var signature = reader.GetBlobReader(reader.GetTypeSpecification(specification).Signature);
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return default(TypeDefinitionHandle);
        signature.ReadCompressedInteger(); // a class or a value type
        return signature.ReadTypeHandle();
    }
}
