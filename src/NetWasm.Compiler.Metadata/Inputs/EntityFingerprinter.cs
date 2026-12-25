// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// A definition is fingerprinted as its namer names it. A reference to an assembly, a module, a type or a member, a type
/// specification or a method instantiation is fingerprinted by its names and signature: its row says only when the compiler
/// first needed it, so an edit to one body can move the rows other bodies use.
/// </summary>
internal sealed class EntityFingerprinter : IEntityFingerprinter
{
    private readonly MetadataReader _reader;
    private readonly IDefinitionNamer _definitions;
    private readonly DefinitionNames _names;
    private readonly ISignatureContentWriter _signatures;
    private readonly UInt128[] _assemblyReferences;
    private readonly UInt128[] _moduleReferences;
    private readonly UInt128[] _typeReferences;
    private readonly UInt128[] _memberReferences;
    private readonly UInt128[] _typeSpecifications;
    private readonly UInt128[] _methodSpecifications;

    public EntityFingerprinter(MetadataReader reader, IDefinitionNamer definitions, DefinitionNames names,
        ISignatureContentWriter signatures)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _assemblyReferences = Rows(TableIndex.AssemblyRef);
        _moduleReferences = Rows(TableIndex.ModuleRef);
        _typeReferences = Rows(TableIndex.TypeRef);
        _memberReferences = Rows(TableIndex.MemberRef);
        _typeSpecifications = Rows(TableIndex.TypeSpec);
        _methodSpecifications = Rows(TableIndex.MethodSpec);
    }

    public UInt128 Fingerprint(EntityHandle handle)
    {
        if (handle.IsNil) return default;
        if (handle.Kind is HandleKind.TypeDefinition or HandleKind.FieldDefinition or HandleKind.MethodDefinition or
            HandleKind.PropertyDefinition or HandleKind.EventDefinition)
        {
            return _definitions.Name(handle);
        }
        UInt128 token = (uint)MetadataTokens.GetToken(handle);
        var row = MetadataTokens.GetRowNumber(handle);
        if (Known(handle.Kind) is not { } known || row >= known.Length) return token;
        if (known[row] != default) return known[row];
        // Until it is read it is its token, so a reference that names itself, which valid metadata has none of, ends here.
        known[row] = token;
        var content = new ArrayBufferWriter<byte>();
        Write(content, handle);
        return known[row] = XxHash128.HashToUInt128(content.WrittenSpan);
    }

    private UInt128[] Rows(TableIndex table) => new UInt128[_reader.GetTableRowCount(table) + 1];

    private UInt128[]? Known(HandleKind kind) => kind switch
    {
        HandleKind.AssemblyReference => _assemblyReferences,
        HandleKind.ModuleReference => _moduleReferences,
        HandleKind.TypeReference => _typeReferences,
        HandleKind.MemberReference => _memberReferences,
        HandleKind.TypeSpecification => _typeSpecifications,
        HandleKind.MethodSpecification => _methodSpecifications,
        _ => null,
    };

    private void Write(ArrayBufferWriter<byte> content, EntityHandle handle)
    {
        content.Write([(byte)handle.Kind]);
        switch (handle.Kind)
        {
            case HandleKind.AssemblyReference:
                var assembly = _reader.GetAssemblyReference((AssemblyReferenceHandle)handle);
                Write(content, assembly.Name);
                Write(content, assembly.Culture);
                Write(content, assembly.Version.ToString());
                content.Write(_reader.GetBlobBytes(assembly.PublicKeyOrToken));
                break;
            case HandleKind.ModuleReference:
                Write(content, _reader.GetModuleReference((ModuleReferenceHandle)handle).Name);
                break;
            case HandleKind.TypeReference:
                var type = _reader.GetTypeReference((TypeReferenceHandle)handle);
                Write(content, Fingerprint(type.ResolutionScope));
                Write(content, type.Namespace);
                Write(content, type.Name);
                break;
            case HandleKind.MemberReference:
                var member = _reader.GetMemberReference((MemberReferenceHandle)handle);
                Write(content, Fingerprint(member.Parent));
                Write(content, _names.Of(handle, _reader.GetString(member.Name)));
                _signatures.Write(content, SignatureForm.Member, _reader.GetBlobReader(member.Signature), this);
                break;
            case HandleKind.TypeSpecification:
                var specification = _reader.GetTypeSpecification((TypeSpecificationHandle)handle);
                _signatures.Write(content, SignatureForm.Type, _reader.GetBlobReader(specification.Signature), this);
                break;
            default:
                var method = _reader.GetMethodSpecification((MethodSpecificationHandle)handle);
                Write(content, Fingerprint(method.Method));
                _signatures.Write(content, SignatureForm.Member, _reader.GetBlobReader(method.Signature), this);
                break;
        }
    }

    private void Write(ArrayBufferWriter<byte> content, StringHandle handle) => Write(content, _reader.GetString(handle));

    private static void Write(ArrayBufferWriter<byte> content, string text)
    {
        BinaryPrimitives.WriteInt32LittleEndian(content.GetSpan(4), text.Length);
        content.Advance(4);
        content.Write(MemoryMarshal.AsBytes(text.AsSpan()));
    }

    private static void Write(ArrayBufferWriter<byte> content, UInt128 fingerprint)
    {
        BinaryPrimitives.WriteUInt128LittleEndian(content.GetSpan(16), fingerprint);
        content.Advance(16);
    }
}
