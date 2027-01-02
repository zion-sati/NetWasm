// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.FastEdits.Outlines;

/// <summary>Names what the tokens of one assembly stand for.</summary>
internal sealed class MetadataNames(MetadataReader reader)
{
    public SignatureNames Signatures { get; } = new();

    public string Name(EntityHandle handle) => handle.Kind switch
    {
        HandleKind.TypeDefinition => Signatures.GetTypeFromDefinition(reader, (TypeDefinitionHandle)handle, 0),
        HandleKind.TypeReference => Signatures.GetTypeFromReference(reader, (TypeReferenceHandle)handle, 0),
        HandleKind.TypeSpecification => Signatures.GetTypeFromSpecification(reader, null, (TypeSpecificationHandle)handle, 0),
        HandleKind.MethodDefinition => Name(reader.GetMethodDefinition((MethodDefinitionHandle)handle)),
        HandleKind.FieldDefinition => Name(reader.GetFieldDefinition((FieldDefinitionHandle)handle)),
        HandleKind.MemberReference => Name(reader.GetMemberReference((MemberReferenceHandle)handle)),
        HandleKind.MethodSpecification => Name(reader.GetMethodSpecification((MethodSpecificationHandle)handle)),
        HandleKind.StandaloneSignature => SignatureNames.Name(reader.GetStandaloneSignature((StandaloneSignatureHandle)handle).DecodeMethodSignature(Signatures, null)),
        _ => throw new BuildNeededException($"The assembly names a {handle.Kind} where none is expected."),
    };

    private string Name(MethodDefinition method) =>
        $"{Name(method.GetDeclaringType())}::{reader.GetString(method.Name)}{SignatureNames.Name(method.DecodeSignature(Signatures, null))}";

    private string Name(FieldDefinition field) =>
        $"{Name(field.GetDeclaringType())}::{reader.GetString(field.Name)} {field.DecodeSignature(Signatures, null)}";

    private string Name(MemberReference member) =>
        $"{Name(member.Parent)}::{reader.GetString(member.Name)}{(member.GetKind() == MemberReferenceKind.Field
            ? " " + member.DecodeFieldSignature(Signatures, null)
            : SignatureNames.Name(member.DecodeMethodSignature(Signatures, null)))}";

    private string Name(MethodSpecification method) => $"{Name(method.Method)}<{string.Join(',', method.DecodeSignature(Signatures, null))}>";
}
