// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// The fingerprint of a part of an assembly's metadata, by value: an entity is what its fingerprinter says it is, whatever its
/// row, and a name or a blob its content.
/// </summary>
internal sealed class ShapeHash(MetadataReader reader, ISignatureContentWriter signatures, IEntityFingerprinter entities)
{
    private readonly XxHash128 _hash = new();
    private readonly XxHash128 _annotations = new();
    private readonly byte[] _scratch = new byte[16];
    private readonly ArrayBufferWriter<byte> _signature = new();

    private int _owner;

    // The fingerprint of what was added since the last.
    internal ShapeFingerprint Finish()
    {
        _owner = 0;
        return new(Finish(_hash), Finish(_annotations));
    }

    private static InputFingerprint Finish(XxHash128 hash)
    {
        var digest = hash.GetCurrentHashAsUInt128();
        hash.Reset();
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    internal void Tag(int tag) => Int(-1000 - tag);

    internal void Int(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(_scratch, value);
        _hash.Append(_scratch.AsSpan(0, 4));
    }

    internal void Long(long value)
    {
        BinaryPrimitives.WriteInt64LittleEndian(_scratch, value);
        _hash.Append(_scratch.AsSpan(0, 8));
    }

    internal void Token(EntityHandle handle)
    {
        BinaryPrimitives.WriteUInt128LittleEndian(_scratch, entities.Fingerprint(handle));
        _hash.Append(_scratch);
    }

    internal void Signature(BlobHandle handle)
    {
        _signature.ResetWrittenCount();
        signatures.Write(_signature, SignatureForm.Member, reader.GetBlobReader(handle), entities);
        _hash.Append(_signature.WrittenSpan);
    }

    internal void Fingerprint(InputFingerprint value)
    {
        Long((long)value.First);
        Long((long)value.Second);
    }

    internal void String(StringHandle handle)
    {
        if (handle.IsNil)
        {
            Int(-1);
            return;
        }
        String(reader.GetString(handle));
    }

    internal void String(string value)
    {
        Int(value.Length);
        _hash.Append(MemoryMarshal.AsBytes(value.AsSpan()));
    }

    internal void Blob(BlobHandle handle)
    {
        if (handle.IsNil)
        {
            Int(-1);
            return;
        }
        var blob = reader.GetBlobReader(handle);
        Bytes(blob.ReadBytes(blob.Length));
    }

    internal void Bytes(ReadOnlySpan<byte> bytes)
    {
        Int(bytes.Length);
        _hash.Append(bytes);
    }

    internal void Attributes(CustomAttributeHandleCollection attributes, CustomAttributeHandle except = default, CustomAttributeHandle annotation = default)
    {
        _owner++;
        foreach (var handle in attributes)
        {
            if (handle == except) continue;
            var attribute = reader.GetCustomAttribute(handle);
            var type = AttributeType(attribute.Constructor);
            if (handle == annotation || type is "NullableAttribute" or "NullableContextAttribute")
            {
                Annotation(type, attribute.Value);
                continue;
            }
            Tag(1);
            Token(attribute.Constructor);
            // Its value is the name of the type the C# compiler made of the method, which says only where the method stands.
            if (attribute.Constructor.Kind != HandleKind.MemberReference || !type.EndsWith("StateMachineAttribute", StringComparison.Ordinal)) Blob(attribute.Value);
        }
        Tag(0);
    }

    // Which of the definition's parts it is of, its type and its value.
    private void Annotation(string type, BlobHandle value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(_scratch, _owner);
        _annotations.Append(_scratch.AsSpan(0, 4));
        _annotations.Append(MemoryMarshal.AsBytes(type.AsSpan()));
        _annotations.Append(reader.GetBlobBytes(value));
    }

    internal void Constant(ConstantHandle handle)
    {
        if (handle.IsNil)
        {
            Int(-1);
            return;
        }
        var constant = reader.GetConstant(handle);
        Int((int)constant.TypeCode);
        Blob(constant.Value);
    }

    internal void Security(DeclarativeSecurityAttributeHandleCollection attributes)
    {
        Int(attributes.Count);
        foreach (var handle in attributes)
        {
            var security = reader.GetDeclarativeSecurityAttribute(handle);
            Int((int)security.Action);
            Blob(security.PermissionSet);
        }
    }

    internal void GenericParameters(GenericParameterHandleCollection parameters)
    {
        Int(parameters.Count);
        foreach (var handle in parameters)
        {
            var parameter = reader.GetGenericParameter(handle);
            Int((int)parameter.Attributes);
            String(parameter.Name);
            Attributes(parameter.GetCustomAttributes());
            foreach (var constraintHandle in parameter.GetConstraints())
            {
                var constraint = reader.GetGenericParameterConstraint(constraintHandle);
                Token(constraint.Type);
                Attributes(constraint.GetCustomAttributes());
            }
            Tag(0);
        }
    }

    // The name of the attribute's type, which the C# compiler writes into the assembly where no reference has it; none for a
    // generic one.
    private string AttributeType(EntityHandle constructor)
    {
        var type = constructor.Kind == HandleKind.MemberReference
            ? reader.GetMemberReference((MemberReferenceHandle)constructor).Parent
            : reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType();
        return type.Kind switch
        {
            HandleKind.TypeReference => reader.GetString(reader.GetTypeReference((TypeReferenceHandle)type).Name),
            HandleKind.TypeDefinition => reader.GetString(reader.GetTypeDefinition((TypeDefinitionHandle)type).Name),
            _ => "",
        };
    }
}
