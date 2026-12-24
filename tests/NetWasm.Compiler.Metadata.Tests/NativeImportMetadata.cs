// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Tests;

// The metadata of a native import (a P/Invoke method with its module, parameters and attributes) built a piece at a time.
internal static class NativeImportMetadata
{
    public static MetadataFixture Create(
        bool pinvoke = true,
        bool module = true,
        bool varargs = false,
        byte[]? marshalling = null,
        string? attribute = null,
        bool localConstructor = false,
        bool genericAttribute = false,
        bool fixedArgument = false,
        string? namedArgument = null,
        bool nullCallConvention = false,
        bool winApi = false)
    {
        var metadata = new MetadataBuilder();
        var owningModule = metadata.AddModule(0, metadata.GetOrAddString("NativeMetadata"),
            metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddTypeDefinition(TypeAttributes.NotPublic,
            default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature(varargs
            ? SignatureCallingConvention.VarArgs : SignatureCallingConvention.Default)
            .Parameters(0, result => result.Void(), _ => { });
        var method = metadata.AddMethodDefinition(MethodAttributes.Static |
            (pinvoke ? MethodAttributes.PinvokeImpl : 0), MethodImplAttributes.IL,
            metadata.GetOrAddString("Call"), metadata.GetOrAddBlob(signature),
            0, MetadataTokens.ParameterHandle(1));
        if (pinvoke)
        {
            var library = module ? metadata.AddModuleReference(
                metadata.GetOrAddString("logical-library")) : default;
            metadata.AddMethodImport(method, (winApi ? MethodImportAttributes.CallingConventionWinApi :
                MethodImportAttributes.CallingConventionCDecl) | MethodImportAttributes.ExactSpelling,
                metadata.GetOrAddString("native_entry"), library);
        }
        if (marshalling is not null)
        {
            var parameter = metadata.AddParameter(ParameterAttributes.HasFieldMarshal,
                metadata.GetOrAddString("result"), 0);
            metadata.AddMarshallingDescriptor(parameter, metadata.GetOrAddBlob(marshalling));
        }
        if (attribute is not null)
        {
            var typeNamespace = metadata.GetOrAddString("System.Runtime.InteropServices");
            var typeName = metadata.GetOrAddString(attribute);
            EntityHandle constructor;
            if (localConstructor)
            {
                metadata.AddTypeDefinition(TypeAttributes.Public, typeNamespace, typeName,
                    default, MetadataTokens.FieldDefinitionHandle(1),
                    MetadataTokens.MethodDefinitionHandle(2));
                constructor = metadata.AddMethodDefinition(MethodAttributes.Public,
                    MethodImplAttributes.IL, metadata.GetOrAddString(".ctor"),
                    metadata.GetOrAddBlob(signature), 0, MetadataTokens.ParameterHandle(marshalling is not null ? 2 : 1));
            }
            else
            {
                EntityHandle type = metadata.AddTypeReference(owningModule,
                    typeNamespace, typeName);
                if (genericAttribute)
                {
                    var instantiated = new BlobBuilder();
                    new BlobEncoder(instantiated).TypeSpecificationSignature()
                        .GenericInstantiation(type, 1, isValueType: false)
                        .AddArgument().Int32();
                    type = metadata.AddTypeSpecification(metadata.GetOrAddBlob(instantiated));
                }
                var constructorSignature = new BlobBuilder();
                new BlobEncoder(constructorSignature)
                    .MethodSignature(isInstanceMethod: true)
                    .Parameters(
                        fixedArgument ? 1 : 0,
                        result => result.Void(),
                        parameters =>
                        {
                            if (fixedArgument)
                            {
                                parameters.AddParameter().Type().Int32();
                            }
                        });
                constructor = metadata.AddMemberReference(
                    type,
                    metadata.GetOrAddString(".ctor"),
                    metadata.GetOrAddBlob(constructorSignature));
            }
            var payload = new BlobBuilder();
            payload.WriteUInt16(1);
            if (fixedArgument)
            {
                payload.WriteInt32(1);
            }
            payload.WriteUInt16((ushort)(namedArgument is null && !nullCallConvention ? 0 : 1));
            if (nullCallConvention)
            {
                payload.WriteByte(0x54); // property
                payload.WriteByte(0x1d); // single-dimensional array
                payload.WriteByte(0x50); // System.Type
                payload.WriteSerializedString("CallConvs");
                payload.WriteInt32(1);
                payload.WriteSerializedString(null);
            }
            else if (namedArgument is not null)
            {
                payload.WriteByte(0x54); // property
                payload.WriteByte(0x08); // int32
                payload.WriteSerializedString(namedArgument);
                payload.WriteInt32(1);
            }
            metadata.AddCustomAttribute(
                method,
                constructor,
                metadata.GetOrAddBlob(payload));
        }
        var image = new BlobBuilder();
        new MetadataRootBuilder(metadata).Serialize(image, 0, 0);
        return new(MetadataReaderProvider.FromMetadataImage(image.ToImmutableArray()), method);
    }

    public static byte[] GenericImportImage()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Native.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Native"), new(1, 0), default, default, 0, 0);
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature(genericParameterCount: 1)
            .Parameters(2, returnType => returnType.Void(), parameters =>
            {
                parameters.AddParameter().Type().Int32();
                parameters.AddParameter().Type().Int32();
            });
        var outParameter = metadata.AddParameter(ParameterAttributes.Out, metadata.GetOrAddString("result"), 1);
        metadata.AddParameter(ParameterAttributes.In, metadata.GetOrAddString("value"), 2);
        var method = metadata.AddMethodDefinition(
            MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.PinvokeImpl | MethodAttributes.HideBySig,
            MethodImplAttributes.PreserveSig, metadata.GetOrAddString("Call"), metadata.GetOrAddBlob(signature), -1,
            outParameter);
        metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), method);
        metadata.AddGenericParameter(method, GenericParameterAttributes.None, metadata.GetOrAddString("T"), 0);
        var module = metadata.AddModuleReference(metadata.GetOrAddString("native"));
        metadata.AddMethodImport(method, MethodImportAttributes.CallingConventionCDecl, metadata.GetOrAddString("call"), module);
        var image = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new BlobBuilder()).Serialize(image);
        return image.ToArray();
    }

    public sealed class MetadataFixture(
        MetadataReaderProvider provider,
        MethodDefinitionHandle method) : IDisposable
    {
        public MetadataReader Reader { get; } = provider.GetMetadataReader();
        public MethodDefinitionHandle Method { get; } = method;
        public void Dispose() => provider.Dispose();
    }
}
