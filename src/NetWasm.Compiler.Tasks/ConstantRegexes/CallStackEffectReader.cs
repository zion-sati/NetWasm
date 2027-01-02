// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class CallStackEffectReader : ICallStackEffectReader
{
    public CallStackEffect Read(MetadataReader metadata, EntityHandle method)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var signature = metadata.GetBlobReader(Signature(metadata, method));
        var header = signature.ReadSignatureHeader();
        if (header.IsGeneric)
            signature.ReadCompressedInteger();
        var parameters = signature.ReadCompressedInteger();
        var type = signature.ReadSignatureTypeCode();
        while (type is SignatureTypeCode.RequiredModifier or SignatureTypeCode.OptionalModifier)
        {
            signature.ReadTypeHandle();
            type = signature.ReadSignatureTypeCode();
        }
        return new(parameters, header.IsInstance && !header.HasExplicitThis, type != SignatureTypeCode.Void);
    }

    private static BlobHandle Signature(MetadataReader metadata, EntityHandle method) => method.Kind switch
    {
        HandleKind.MethodDefinition => metadata.GetMethodDefinition((MethodDefinitionHandle)method).Signature,
        HandleKind.MemberReference => metadata.GetMemberReference((MemberReferenceHandle)method).Signature,
        HandleKind.MethodSpecification => Signature(metadata, metadata.GetMethodSpecification((MethodSpecificationHandle)method).Method),
        HandleKind.StandaloneSignature => metadata.GetStandaloneSignature((StandaloneSignatureHandle)method).Signature,
        _ => throw new BadImageFormatException($"A call names a {method.Kind}."),
    };
}
