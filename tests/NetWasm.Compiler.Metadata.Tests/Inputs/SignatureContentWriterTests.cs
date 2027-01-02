// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

// A type token in a signature is written as what it names, and every other number of the signature as it is, also where it
// has the value of an element type a token follows.
public sealed class SignatureContentWriterTests
{
    // Each signature has one type token, 0x05, the first type reference; the last number after it is not a token.
    [Theory]
    [InlineData(new byte[] { 0x06, 0x12, 0x05 })] // field: class
    [InlineData(new byte[] { 0x06, 0x1F, 0x05, 0x08 })] // field: required modifier, int
    [InlineData(new byte[] { 0x06, 0x20, 0x05, 0x0F, 0x08 })] // field: optional modifier, int*
    [InlineData(new byte[] { 0x07, 0x02, 0x45, 0x10, 0x08, 0x1D, 0x11, 0x05 })] // locals: pinned int&, value type[]
    [InlineData(new byte[] { 0x0A, 0x02, 0x13, 0x12, 0x12, 0x05 })] // method instantiation: !18, class
    [InlineData(new byte[] { 0x10, 0x12, 0x01, 0x1E, 0x11, 0x12, 0x05 })] // method of 18 type parameters: !!17 (class)
    [InlineData(new byte[] { 0x05, 0x02, 0x01, 0x08, 0x41, 0x12, 0x05 })] // vararg: void (int, ..., class)
    [InlineData(new byte[] { 0x28, 0x00, 0x12, 0x05 })] // property: class
    [InlineData(new byte[] { 0x06, 0x14, 0x12, 0x05, 0x12, 0x01, 0x12, 0x01, 0x11 })] // array of rank 18, a size and a bound
    [InlineData(new byte[] { 0x06, 0x15, 0x12, 0x05, 0x02, 0x08, 0x13, 0x12 })] // generic instance: <int, !18>
    [InlineData(new byte[] { 0x06, 0x1B, 0x00, 0x01, 0x01, 0x12, 0x05 })] // function pointer: void (class)
    // method instantiation: the element types nothing follows (typed reference, nint, nuint, object and two unused codes), class
    [InlineData(new byte[] { 0x0A, 0x07, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1C, 0x12, 0x05 })]
    public void OnlyTheTypeTokenIsWrittenAsWhatItNames(byte[] signature)
    {
        var entities = new Entities();

        var written = Member(signature, entities);

        Assert.Equal([MetadataTokens.TypeReferenceHandle(1)], entities.Asked);
        Assert.NotEqual(written, Member(signature, new Entities { Shift = 1 }));
    }

    [Fact]
    public void ATypeSpecificationIsATypeAlone()
    {
        var entities = new Entities();

        Assert.NotEqual(Type([0x1D, 0x12, 0x05], entities), Type([0x1D, 0x12, 0x05], new Entities { Shift = 1 }));
        Assert.Equal([MetadataTokens.TypeReferenceHandle(1)], entities.Asked);
    }

    // Cut off, or with more after its end: any byte of it changes what is written.
    [Theory]
    [InlineData(new byte[] { 0x07, 0x02, 0x08 }, new byte[] { 0x07, 0x02, 0x09 })]
    [InlineData(new byte[] { 0x06, 0x08, 0x01 }, new byte[] { 0x06, 0x08, 0x02 })]
    [InlineData(new byte[] { }, new byte[] { 0x07 })]
    public void ASignatureThatDoesNotFollowTheLayoutIsItsBytes(byte[] left, byte[] right) =>
        Assert.NotEqual(Member(left, new Entities()), Member(right, new Entities()));

    private static byte[] Member(byte[] signature, IEntityFingerprinter entities) =>
        Write(signature, SignatureForm.Member, entities);

    private static byte[] Type(byte[] signature, IEntityFingerprinter entities) =>
        Write(signature, SignatureForm.Type, entities);

    private static byte[] Write(byte[] signature, SignatureForm form, IEntityFingerprinter entities)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Signature.dll"), default, default, default);
        var handle = metadata.AddStandaloneSignature(metadata.GetOrAddBlob(signature));
        var reader = InputMetadata.Read(metadata);
        var content = new ArrayBufferWriter<byte>();
        new SignatureContentWriter().Write(content, form, reader.GetBlobReader(reader.GetStandaloneSignature(handle).Signature), entities);
        return content.WrittenSpan.ToArray();
    }

    private sealed class Entities : IEntityFingerprinter
    {
        public uint Shift { get; init; }

        public List<EntityHandle> Asked { get; } = [];

        public UInt128 Fingerprint(EntityHandle handle)
        {
            Asked.Add(handle);
            return (uint)MetadataTokens.GetToken(handle) + Shift;
        }
    }
}
