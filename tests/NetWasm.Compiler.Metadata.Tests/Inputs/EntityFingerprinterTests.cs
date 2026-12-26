// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

// A reference is what it names, wherever its row is; a definition is its row.
public sealed class EntityFingerprinterTests
{
    [Theory]
    [InlineData(HandleKind.TypeReference)]
    [InlineData(HandleKind.MemberReference)]
    [InlineData(HandleKind.TypeSpecification)]
    [InlineData(HandleKind.MethodSpecification)]
    public void AReferenceKeepsItsFingerprintWhenItsRowMoves(HandleKind kind)
    {
        var (before, first) = References("Box", moved: false);
        var (after, second) = References("Box", moved: true);
        var (other, third) = References("Bag", moved: false);

        Assert.NotEqual(first[kind], second[kind]);
        Assert.Equal(before.Fingerprint(first[kind]), after.Fingerprint(second[kind]));
        Assert.Equal(before.Fingerprint(first[kind]), before.Fingerprint(first[kind]));
        Assert.NotEqual(before.Fingerprint(first[kind]), other.Fingerprint(third[kind]));
    }

    [Fact]
    public void ADefinitionARowTheTableHasNotAndNothingAreTheirTokens()
    {
        var (entities, _) = References("Box", moved: false);

        Assert.Equal(0x02000007u, entities.Fingerprint(MetadataTokens.TypeDefinitionHandle(7)));
        Assert.Equal(0x0A000063u, entities.Fingerprint(MetadataTokens.MemberReferenceHandle(99)));
        Assert.Equal(default, entities.Fingerprint(default));
    }

    // Only invalid metadata has a specification that names itself.
    [Fact]
    public void ASpecificationThatNamesItselfEnds()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Loop.dll"), default, default, default);
        // class, and the coded index of the first type specification
        metadata.AddTypeSpecification(metadata.GetOrAddBlob(new byte[] { 0x12, (1 << 2) | 2 }));

        Assert.NotEqual(default, Create(metadata).Fingerprint(MetadataTokens.TypeSpecificationHandle(1)));
    }

    // One reference of each kind, all through List<name>.Add<name>: moved puts another of each before it.
    private static (IEntityFingerprinter Entities, Dictionary<HandleKind, EntityHandle> Handles) References(string name, bool moved)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("References.dll"), default, default, default);
        var runtime = metadata.AddAssemblyReference(metadata.GetOrAddString("System.Runtime"), new(11, 0), default, default, 0, default);
        if (moved) Add("Moves");
        var handles = Add(name);
        return (Create(metadata), handles);

        Dictionary<HandleKind, EntityHandle> Add(string argument)
        {
            var type = metadata.AddTypeReference(runtime, metadata.GetOrAddString("Names"), metadata.GetOrAddString(argument));
            var list = new BlobBuilder();
            new BlobEncoder(list).TypeSpecificationSignature().GenericInstantiation(type, 1, isValueType: false)
                .AddArgument().Type(type, isValueType: false);
            var specification = metadata.AddTypeSpecification(metadata.GetOrAddBlob(list));
            var add = new BlobBuilder();
            new BlobEncoder(add).MethodSignature(genericParameterCount: 1, isInstanceMethod: true)
                .Parameters(1, result => result.Void(), parameters => parameters.AddParameter().Type().Type(type, isValueType: false));
            var member = metadata.AddMemberReference(specification, metadata.GetOrAddString("Add"), metadata.GetOrAddBlob(add));
            var arguments = new BlobBuilder();
            new BlobEncoder(arguments).MethodSpecificationSignature(1).AddArgument().Type(type, isValueType: false);
            var method = metadata.AddMethodSpecification(member, metadata.GetOrAddBlob(arguments));
            return new()
            {
                [HandleKind.TypeReference] = type,
                [HandleKind.MemberReference] = member,
                [HandleKind.TypeSpecification] = specification,
                [HandleKind.MethodSpecification] = method,
            };
        }
    }

    private static IEntityFingerprinter Create(MetadataBuilder metadata) =>
        new EntityFingerprinterFactory(new SignatureContentWriter()).Create(InputMetadata.Read(metadata), new TokenDefinitionNamer(DefinitionTokens.Image), DefinitionNames.Image);
}
