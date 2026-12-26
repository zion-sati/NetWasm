// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using static NetWasm.Compiler.Tests.EnumMetadataFixtures;

namespace NetWasm.Compiler.Tests;

// The builder over fakes of its three actors: which of them it asks for each pending enum, in which order, and what it publishes.
public sealed class EnumMetadataBuilderTests
{
    private readonly ManagedStaticDataBuildState _state = new();
    private readonly Fakes _fakes = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new EnumMetadataBuilder(
            missing == 0 ? null! : _state,
            missing == 1 ? null! : _fakes,
            missing == 2 ? null! : _fakes,
            missing == 3 ? null! : _fakes));

    [Fact]
    public void NothingPendingPublishesAndAsksNothing()
    {
        Builder().Build();

        Assert.Empty(_state.EnumMetadata);
        Assert.Empty(_fakes.Calls);
    }

    [Fact]
    public void EnumsArePublishedInTypeIdOrder()
    {
        Add(Pending(5, EnumMetadataPayload.None));
        Add(Pending(2, EnumMetadataPayload.None));
        Add(Pending(9, EnumMetadataPayload.None));

        Builder().Build();

        Assert.Equal([2, 5, 9], _state.EnumMetadata.Select(metadata => metadata.TypeId.Value));
    }

    [Fact]
    public void WithoutPayloadOnlyTheFactsArePublishedButTheUnderlyingTypeIsStillRead()
    {
        var pending = Pending(3, EnumMetadataPayload.None, isFlags: true, isOpen: true, members: [new("A", 1)]);
        Add(pending);

        Builder().Build();

        var metadata = Assert.Single(_state.EnumMetadata);
        Assert.Equal(new EnumMetadataLayout(pending.Type, pending.EnumType, 3, 0, pending.UnderlyingType, true, true, []), metadata);
        Assert.Equal(["code"], _fakes.Calls);
    }

    [Fact]
    public void AnUnsupportedUnderlyingTypeIsRejectedEvenWithoutPayload()
    {
        Add(Pending(3, EnumMetadataPayload.None));
        _fakes.RejectCodes = true;

        Assert.Throws<InvalidOperationException>(() => Builder().Build());
        Assert.Empty(_state.EnumMetadata);
    }

    [Fact]
    public void ValuesOrNamesPublishTheLaidOutMembersWithoutADescriptor()
    {
        var pending = Pending(4, EnumMetadataPayload.Values | EnumMetadataPayload.Names, members: [new("A", 1)]);
        Add(pending);

        Builder().Build();

        var metadata = Assert.Single(_state.EnumMetadata);
        Assert.Equal(0, metadata.Address.Value);
        Assert.Equal(_fakes.Members, metadata.Members);
        Assert.Equal(["code", "layout"], _fakes.Calls);
    }

    [Fact]
    public void ARuntimeDescriptorIsWrittenFromTheCodeAndTheLaidOutMembersAndItsAddressPublished()
    {
        var pending = Pending(6, EnumMetadataPayload.RuntimeDescriptor | EnumMetadataPayload.Values, members: [new("A", 1)]);
        Add(pending);

        Builder().Build();

        var metadata = Assert.Single(_state.EnumMetadata);
        Assert.Equal(_fakes.DescriptorAddress, metadata.Address.Value);
        Assert.Equal(_fakes.Members, metadata.Members);
        Assert.Equal(["code", "layout", "descriptor"], _fakes.Calls);
        Assert.Same(pending, _fakes.Described);
        Assert.Equal(_fakes.Code, _fakes.DescribedCode);
        Assert.Equal(_fakes.Members, _fakes.DescribedMembers);
        Assert.Equal((pending.Type, pending.EnumType, pending.UnderlyingType), (metadata.Type, metadata.EnumType, metadata.UnderlyingType));
    }

    private EnumMetadataBuilder Builder() => new(_state, _fakes, _fakes, _fakes);

    private void Add(PendingEnumMetadata pending) => _state.PendingEnumMetadata[pending.EnumType] = pending;

    private sealed class Fakes : IEnumUnderlyingTypeCodeReader, IEnumMemberLayouter, IEnumRuntimeDescriptorWriter
    {
        public List<string> Calls { get; } = [];

        public bool RejectCodes { get; set; }

        public int Code { get; } = 5;

        public int DescriptorAddress { get; } = 4096;

        public ImmutableArray<EnumMetadataMemberLayout> Members { get; } = [new("A", 1, new(100, 1, 8))];

        public PendingEnumMetadata? Described { get; private set; }

        public int DescribedCode { get; private set; }

        public ImmutableArray<EnumMetadataMemberLayout> DescribedMembers { get; private set; }

        public int Read(CliTypeIdentity type)
        {
            Calls.Add("code");
            return RejectCodes ? throw new InvalidOperationException() : Code;
        }

        public ImmutableArray<EnumMetadataMemberLayout> Layout(PendingEnumMetadata pending)
        {
            Calls.Add("layout");
            return Members;
        }

        public int Write(PendingEnumMetadata pending, int underlyingTypeCode, ImmutableArray<EnumMetadataMemberLayout> members)
        {
            Calls.Add("descriptor");
            Described = pending;
            DescribedCode = underlyingTypeCode;
            DescribedMembers = members;
            return DescriptorAddress;
        }
    }
}
