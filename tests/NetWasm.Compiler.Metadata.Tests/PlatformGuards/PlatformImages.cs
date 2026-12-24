// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests.PlatformGuards;

// Metadata images whose member references are the platform tests a method can call.
internal static class PlatformImages
{
    internal sealed record PlatformMember(string Namespace, string Type, string Name, int Int32Parameters = 0,
        bool StringParameter = false, bool OSPlatformParameter = false, bool ReturnsOSPlatform = false,
        bool ReturnsBool = true);

    internal static byte[] PlatformImage(string owner, params PlatformMember[] members) =>
        PlatformImageWithStrings(owner, members, []);

    // Member references 0x0a000001 onwards, in order, and user strings in order from 0x70000001.
    internal static byte[] PlatformImageWithStrings(string owner, PlatformMember[] members, string[] strings)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Consumer.dll"), metadata.GetOrAddGuid(Guid.Empty), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Consumer"), new(1, 0), default, default, 0, 0);
        metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"),
            default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var assembly = metadata.AddAssemblyReference(metadata.GetOrAddString(owner), new(1, 0), default, default, 0, default);
        var platform = metadata.AddTypeReference(assembly, metadata.GetOrAddString("System.Runtime.InteropServices"),
            metadata.GetOrAddString("OSPlatform"));
        foreach (var member in members)
        {
            var type = metadata.AddTypeReference(assembly, metadata.GetOrAddString(member.Namespace),
                metadata.GetOrAddString(member.Type));
            var signature = new BlobBuilder();
            new BlobEncoder(signature).MethodSignature()
                .Parameters(member.Int32Parameters + (member.StringParameter || member.OSPlatformParameter ? 1 : 0),
                    result =>
                    {
                        if (member.ReturnsOSPlatform) result.Type().Type(platform, isValueType: true);
                        else if (member.ReturnsBool) result.Type().Boolean();
                        else result.Type().Int32();
                    },
                    parameters =>
                    {
                        if (member.StringParameter) parameters.AddParameter().Type().String();
                        if (member.OSPlatformParameter) parameters.AddParameter().Type().Type(platform, isValueType: true);
                        for (var index = 0; index < member.Int32Parameters; index++) parameters.AddParameter().Type().Int32();
                    });
            metadata.AddMemberReference(type, metadata.GetOrAddString(member.Name), metadata.GetOrAddBlob(signature));
        }
        foreach (var value in strings) metadata.GetOrAddUserString(value);
        var image = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new BlobBuilder()).Serialize(image);
        return image.ToArray();
    }

    internal static ExceptionRegion Region(ExceptionRegionKind kind, int tryOffset, int tryLength, int handlerOffset,
        int handlerLength, int filter = 0) =>
        (ExceptionRegion)Assert.Single(typeof(ExceptionRegion).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance))
            .Invoke([kind, tryOffset, tryLength, handlerOffset, handlerLength, kind == ExceptionRegionKind.Filter ? filter : 0]);

    internal static MetadataAssemblySnapshot Snapshot(MetadataReader reader) => new(
        new AssemblyIdentity("Consumer"), reader,
        ImmutableDictionary<int, TypeDefinitionModel>.Empty,
        ImmutableDictionary<int, FieldDefinitionModel>.Empty,
        ImmutableDictionary<int, MethodDefinitionModel>.Empty,
        ImmutableDictionary<int, EntityHandle>.Empty);

    // shape: 0 the capability's own; 1 instance; 2 generic; 3 vararg; 4 a parameter; 5 an int result; 6 a member of
    // a type definition rather than a reference.
    internal static byte[] Image(string owner, string member = "get_IsDynamicCodeSupported", string typeName = "RuntimeFeature",
        int shape = 0)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Consumer.dll"), metadata.GetOrAddGuid(Guid.Empty), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Consumer"), new(1, 0), default, default, 0, 0);
        metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"),
            default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        var assembly = metadata.AddAssemblyReference(metadata.GetOrAddString(owner), new(1, 0), default, default, 0, default);
        var type = metadata.AddTypeReference(assembly, metadata.GetOrAddString("System.Runtime.CompilerServices"),
            metadata.GetOrAddString(typeName));
        var signature = new BlobBuilder();
        new BlobEncoder(signature)
            .MethodSignature(shape == 3 ? SignatureCallingConvention.VarArgs : SignatureCallingConvention.Default,
                genericParameterCount: shape == 2 ? 1 : 0, isInstanceMethod: shape == 1)
            .Parameters(shape == 4 ? 1 : 0,
                result => { if (shape == 5) result.Type().Int32(); else result.Type().Boolean(); },
                parameters => { if (shape == 4) parameters.AddParameter().Type().Int32(); });
        metadata.AddMemberReference(shape == 6 ? MetadataTokens.TypeDefinitionHandle(1) : type,
            metadata.GetOrAddString(member), metadata.GetOrAddBlob(signature));
        var image = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new BlobBuilder()).Serialize(image);
        return image.ToArray();
    }
}
