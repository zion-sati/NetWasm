// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Tests;

using static NativeImportMetadata;

public sealed class NativeParameterFactsReaderTests
{
    private readonly INativeParameterFactsReader _reader =
        Assert.IsAssignableFrom<INativeParameterFactsReader>(new NativeParameterFactsReader());

    [Fact]
    public void AMethodWithoutParametersHasNoFacts()
    {
        using var fixture = Create();

        var facts = _reader.Read(fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method), 0);

        Assert.Empty(facts.Flows.Values);
        Assert.Equal(NativeMarshalAsTypes.None, facts.MarshalAs);
        Assert.False(facts.HasMarshalling);
    }

    [Fact]
    public void ReadsEachParametersInAndOutFlow()
    {
        using var image = new PEReader(ImmutableArray.Create(Image()));
        var metadata = image.GetMetadataReader();

        var facts = _reader.Read(metadata, Method(metadata), 2);

        Assert.Equal([NativeParameterFlow.Out, NativeParameterFlow.In], facts.Flows.Values);
        Assert.Equal(NativeMarshalAsTypes.None, facts.MarshalAs);
        Assert.False(facts.HasMarshalling);
    }

    // One native type a stub converts to or accepts (I4) is recorded for its position, the result's too.
    [Fact]
    public void RecordsTheNativeTypeOfAParameterAndOfTheResult()
    {
        using var image = new PEReader(ImmutableArray.Create(Image(result: [0x07], second: [0x07])));
        var metadata = image.GetMetadataReader();

        var facts = _reader.Read(metadata, Method(metadata), 2);

        Assert.Equal(UnmanagedType.I4, facts.MarshalAs.Result);
        Assert.Equal([null, UnmanagedType.I4], facts.MarshalAs.Parameters);
        Assert.False(facts.HasMarshalling);
    }

    // A descriptor longer than one native type (an array of I4 here), or of a type no stub knows (an interface), is
    // marshalling NetWasm cannot express.
    [Theory]
    [InlineData(new byte[] { 0x2A, 0x07 })]
    [InlineData(new byte[] { 0x1C })]
    public void ADescriptorBeyondTheStubsIsMarshalling(byte[] descriptor)
    {
        using var image = new PEReader(ImmutableArray.Create(Image(first: descriptor)));
        var metadata = image.GetMetadataReader();

        var facts = _reader.Read(metadata, Method(metadata), 2);

        Assert.True(facts.HasMarshalling);
        Assert.Equal(NativeMarshalAsTypes.None, facts.MarshalAs);
    }

    [Fact]
    public void ParametersBeyondTheSignaturesCountAreIgnored()
    {
        using var image = new PEReader(ImmutableArray.Create(Image(result: [0x07])));
        var metadata = image.GetMetadataReader();

        var facts = _reader.Read(metadata, Method(metadata), 1);

        Assert.Equal([NativeParameterFlow.Out], facts.Flows.Values);
        Assert.Equal(UnmanagedType.I4, facts.MarshalAs.Result);
        Assert.Equal([null], facts.MarshalAs.Parameters);
    }

    private static MethodDefinition Method(MetadataReader metadata) =>
        metadata.GetMethodDefinition(MetadataTokens.MethodDefinitionHandle(1));

    // A static import of two ints: an optional result descriptor, then parameter 1 ([Out]) and parameter 2 ([In]) with
    // optional marshalling descriptors.
    private static byte[] Image(byte[]? result = null, byte[]? first = null, byte[]? second = null)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Native.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Native"), new(1, 0), default, default, 0, 0);
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature()
            .Parameters(2, returnType => returnType.Void(), parameters =>
            {
                parameters.AddParameter().Type().Int32();
                parameters.AddParameter().Type().Int32();
            });
        ParameterHandle firstRow = default;
        ParameterHandle Add(ParameterAttributes attributes, string name, int sequence, byte[]? descriptor)
        {
            var handle = metadata.AddParameter(
                descriptor is null ? attributes : attributes | ParameterAttributes.HasFieldMarshal,
                metadata.GetOrAddString(name),
                sequence);
            if (descriptor is not null) metadata.AddMarshallingDescriptor(handle, metadata.GetOrAddBlob(descriptor));
            return handle;
        }
        if (result is not null) firstRow = Add(ParameterAttributes.None, "result", 0, result);
        var one = Add(ParameterAttributes.Out, "one", 1, first);
        var two = Add(ParameterAttributes.In, "two", 2, second);
        var method = metadata.AddMethodDefinition(
            MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.PinvokeImpl | MethodAttributes.HideBySig,
            MethodImplAttributes.PreserveSig, metadata.GetOrAddString("Call"), metadata.GetOrAddBlob(signature), -1,
            result is not null ? firstRow : one);
        metadata.AddTypeDefinition(TypeAttributes.NotPublic, default, metadata.GetOrAddString("<Module>"), default,
            MetadataTokens.FieldDefinitionHandle(1), method);
        var module = metadata.AddModuleReference(metadata.GetOrAddString("native"));
        metadata.AddMethodImport(method, MethodImportAttributes.CallingConventionCDecl, metadata.GetOrAddString("call"), module);
        var image = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new BlobBuilder()).Serialize(image);
        return image.ToArray();
    }
}
