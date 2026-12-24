// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Inputs;

internal sealed class AssemblyShapeFingerprinter : IAssemblyShapeFingerprinter
{
    private readonly ISignatureContentWriter _signatures;

    public AssemblyShapeFingerprinter(ISignatureContentWriter signatures)
    {
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    }

    public InputFingerprint Fingerprint(ManagedAssembly assembly, IEntityFingerprinter entities)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(entities);
        var shape = new ShapeHash(assembly.Reader, _signatures, entities);
        shape.Module();
        shape.Tables(assembly);
        shape.Resources(assembly.PortableExecutableReader);
        return shape.Finish();
    }

    // Metadata tables by value, row by row in table order. A definition is named by its token, a reference by what it names.
    private sealed class ShapeHash(MetadataReader reader, ISignatureContentWriter signatures, IEntityFingerprinter entities)
    {
        private readonly XxHash128 _hash = new();
        private readonly byte[] _scratch = new byte[16];
        private readonly ArrayBufferWriter<byte> _signature = new();

        internal InputFingerprint Finish()
        {
            var digest = _hash.GetCurrentHashAsUInt128();
            return new((ulong)(digest >> 64), (ulong)digest);
        }

        internal void Module()
        {
            // The MVID and EnC ids change with any edit; the name and generation do not.
            var module = reader.GetModuleDefinition();
            String(module.Name);
            Int(module.Generation);
            if (reader.IsAssembly)
            {
                var assembly = reader.GetAssemblyDefinition();
                String(assembly.Name);
                String(assembly.Version.ToString());
                String(assembly.Culture);
                Blob(assembly.PublicKey);
                Int((int)assembly.Flags);
                Int((int)assembly.HashAlgorithm);
            }
        }

        internal void Tables(ManagedAssembly assembly)
        {
            Tag(1);
            foreach (var handle in reader.AssemblyReferences)
            {
                var reference = reader.GetAssemblyReference(handle);
                String(reference.Name);
                String(reference.Version.ToString());
                String(reference.Culture);
                Blob(reference.PublicKeyOrToken);
                Int((int)reference.Flags);
            }
            Tag(3);
            foreach (var handle in reader.TypeDefinitions)
            {
                var type = reader.GetTypeDefinition(handle);
                Int((int)type.Attributes);
                String(type.Name);
                String(type.Namespace);
                Token(type.BaseType);
                Token(type.GetDeclaringType());
                var layout = type.GetLayout();
                Int(layout.PackingSize);
                Int(layout.Size);
                Int(type.GetFields().Count);
                foreach (var field in type.GetFields()) Token(field);
                Int(type.GetMethods().Count);
                foreach (var method in type.GetMethods()) Token(method);
                foreach (var implementation in type.GetInterfaceImplementations())
                    Token(reader.GetInterfaceImplementation(implementation).Interface);
                Tag(0);
                foreach (var implementation in type.GetMethodImplementations())
                {
                    var methodImplementation = reader.GetMethodImplementation(implementation);
                    Token(methodImplementation.MethodBody);
                    Token(methodImplementation.MethodDeclaration);
                }
                Tag(0);
                GenericParameters(type.GetGenericParameters());
                foreach (var property in type.GetProperties()) Token(property);
                Tag(0);
                foreach (var @event in type.GetEvents()) Token(@event);
                Tag(0);
            }
            Tag(4);
            foreach (var handle in reader.FieldDefinitions)
            {
                var field = reader.GetFieldDefinition(handle);
                Int((int)field.Attributes);
                String(field.Name);
                Signature(field.Signature);
                Int(field.GetOffset());
                Token(field.GetDefaultValue());
                Blob(field.GetMarshallingDescriptor());
                // Initial data (array and span literals) is read by bodies, so it is shape.
                Bytes(assembly.Fields[MetadataTokens.GetToken(handle)].InitialData.AsSpan());
            }
            Tag(5);
            foreach (var handle in reader.MethodDefinitions)
            {
                var method = reader.GetMethodDefinition(handle);
                Int((int)method.Attributes);
                Int((int)method.ImplAttributes);
                String(method.Name);
                Signature(method.Signature);
                var import = method.GetImport();
                Int((int)import.Attributes);
                String(import.Name);
                Token(import.Module);
                foreach (var parameter in method.GetParameters())
                {
                    var definition = reader.GetParameter(parameter);
                    Int((int)definition.Attributes);
                    Int(definition.SequenceNumber);
                    String(definition.Name);
                    Token(definition.GetDefaultValue());
                    Blob(definition.GetMarshallingDescriptor());
                }
                Tag(0);
                GenericParameters(method.GetGenericParameters());
            }
            Tag(6);
            IdentityRows();
            Tag(7);
            for (var row = 1; row <= reader.GetTableRowCount(TableIndex.Constant); row++)
            {
                var constant = reader.GetConstant(MetadataTokens.ConstantHandle(row));
                Token(constant.Parent);
                Int((int)constant.TypeCode);
                Blob(constant.Value);
            }
            Tag(8);
            foreach (var handle in reader.CustomAttributes)
            {
                var attribute = reader.GetCustomAttribute(handle);
                Token(attribute.Parent);
                Token(attribute.Constructor);
                Blob(attribute.Value);
            }
            Tag(9);
            foreach (var handle in reader.DeclarativeSecurityAttributes)
            {
                var security = reader.GetDeclarativeSecurityAttribute(handle);
                Token(security.Parent);
                Int((int)security.Action);
                Blob(security.PermissionSet);
            }
            Tag(10);
            foreach (var handle in reader.PropertyDefinitions)
            {
                var property = reader.GetPropertyDefinition(handle);
                Int((int)property.Attributes);
                String(property.Name);
                Signature(property.Signature);
                var accessors = property.GetAccessors();
                Token(accessors.Getter);
                Token(accessors.Setter);
                foreach (var other in accessors.Others) Token(other);
                Tag(0);
                Token(property.GetDefaultValue());
            }
            Tag(11);
            foreach (var handle in reader.EventDefinitions)
            {
                var @event = reader.GetEventDefinition(handle);
                Int((int)@event.Attributes);
                String(@event.Name);
                Token(@event.Type);
                var accessors = @event.GetAccessors();
                Token(accessors.Adder);
                Token(accessors.Remover);
                Token(accessors.Raiser);
                foreach (var other in accessors.Others) Token(other);
                Tag(0);
            }
            Tag(12);
            for (var row = 1; row <= reader.GetTableRowCount(TableIndex.ModuleRef); row++)
                String(reader.GetModuleReference(MetadataTokens.ModuleReferenceHandle(row)).Name);
            Tag(15);
            foreach (var handle in reader.ManifestResources)
            {
                var resource = reader.GetManifestResource(handle);
                String(resource.Name);
                Int((int)resource.Attributes);
                Long(resource.Offset);
                Token(resource.Implementation);
            }
            Tag(16);
            foreach (var handle in reader.ExportedTypes)
            {
                var exported = reader.GetExportedType(handle);
                Int((int)exported.Attributes);
                String(exported.Name);
                String(exported.Namespace);
                Token(exported.Implementation);
            }
            Tag(17);
            foreach (var handle in reader.AssemblyFiles)
            {
                var file = reader.GetAssemblyFile(handle);
                String(file.Name);
                Blob(file.HashValue);
                Int(file.ContainsMetadata ? 1 : 0);
            }
        }

        // Embedded resource data, which code may read.
        internal void Resources(PEReader pe)
        {
            Tag(18);
            // A managed assembly always has its CLR header.
            var resources = pe.PEHeaders.CorHeader!.ResourcesDirectory;
            if (resources.Size <= 0)
            {
                Int(0);
                return;
            }
            var block = pe.GetSectionData(resources.RelativeVirtualAddress);
            var length = Math.Min(resources.Size, block.Length);
            Bytes(block.GetContent(0, length).AsSpan());
        }

        // The references whose rows a compile keeps as identities: a method of a multidimensional array is keyed by its
        // reference and its type's specification (ArrayMethodResolver), and the stub an unmanaged calli calls by its
        // signature (FunctionPointerStubLayer).
        private void IdentityRows()
        {
            foreach (var handle in reader.MemberReferences)
            {
                var parent = reader.GetMemberReference(handle).Parent;
                if (parent.Kind != HandleKind.TypeSpecification ||
                    !IsArray(reader.GetTypeSpecification((TypeSpecificationHandle)parent).Signature))
                {
                    continue;
                }
                Int(MetadataTokens.GetToken(handle));
                Int(MetadataTokens.GetToken(parent));
                Token(handle);
            }
            for (var row = 1; row <= reader.GetTableRowCount(TableIndex.StandAloneSig); row++)
            {
                var signature = reader.GetStandaloneSignature(MetadataTokens.StandaloneSignatureHandle(row)).Signature;
                var header = reader.GetBlobReader(signature).ReadSignatureHeader();
                if (header.Kind != SignatureKind.Method ||
                    !UnmanagedCallingConventions.IsUnmanagedHeader((byte)header.CallingConvention))
                {
                    continue;
                }
                Int(row);
                Signature(signature);
            }
        }

        private bool IsArray(BlobHandle specification) =>
            reader.GetBlobReader(specification).ReadSignatureTypeCode() == SignatureTypeCode.Array;

        private void GenericParameters(GenericParameterHandleCollection parameters)
        {
            foreach (var handle in parameters)
            {
                var parameter = reader.GetGenericParameter(handle);
                Int(parameter.Index);
                Int((int)parameter.Attributes);
                String(parameter.Name);
                foreach (var constraint in parameter.GetConstraints())
                    Token(reader.GetGenericParameterConstraint(constraint).Type);
                Tag(0);
            }
            Tag(0);
        }

        private void Tag(int tag) => Int(-1000 - tag);

        private void Int(int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(_scratch, value);
            _hash.Append(_scratch.AsSpan(0, 4));
        }

        private void Long(long value)
        {
            BinaryPrimitives.WriteInt64LittleEndian(_scratch, value);
            _hash.Append(_scratch.AsSpan(0, 8));
        }

        private void Token(EntityHandle handle)
        {
            BinaryPrimitives.WriteUInt128LittleEndian(_scratch, entities.Fingerprint(handle));
            _hash.Append(_scratch);
        }

        private void Signature(BlobHandle handle)
        {
            _signature.ResetWrittenCount();
            signatures.Write(_signature, SignatureForm.Member, reader.GetBlobReader(handle), entities);
            _hash.Append(_signature.WrittenSpan);
        }

        private void String(StringHandle handle)
        {
            if (handle.IsNil)
            {
                Int(-1);
                return;
            }
            String(reader.GetString(handle));
        }

        private void String(string value)
        {
            Int(value.Length);
            _hash.Append(MemoryMarshal.AsBytes(value.AsSpan()));
        }

        private void Blob(BlobHandle handle)
        {
            if (handle.IsNil)
            {
                Int(-1);
                return;
            }
            var blob = reader.GetBlobReader(handle);
            Bytes(blob.ReadBytes(blob.Length));
        }

        private void Bytes(ReadOnlySpan<byte> bytes)
        {
            Int(bytes.Length);
            _hash.Append(bytes);
        }
    }
}
