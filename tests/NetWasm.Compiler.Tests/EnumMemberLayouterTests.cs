// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using static NetWasm.Compiler.Tests.EnumMetadataFixtures;

namespace NetWasm.Compiler.Tests;

// An enum's members in the order desktop .NET lists them, each with the static storage of its name where names are published.
public sealed class EnumMemberLayouterTests
{
    private readonly ManagedStaticDataBuildState _state = new();

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new EnumMemberLayouter(null!));
        Assert.Throws<ArgumentNullException>(() => new EnumMemberLayouter(_state).Layout(null!));
    }

    [Fact]
    public void NoMembersAreNoLayouts() =>
        Assert.Empty(new EnumMemberLayouter(_state).Layout(Pending(1, EnumMetadataPayload.Names)));

    [Fact]
    public void WherePayloadHasNamesEachMemberCarriesItsNameStorage()
    {
        _state.Strings["Red"] = new StringLayout(100, 3, 8);
        _state.Strings["Blue"] = new StringLayout(120, 4, 8);

        var members = new EnumMemberLayouter(_state).Layout(Pending(
            1, EnumMetadataPayload.Names | EnumMetadataPayload.Values, members: [new("Red", 1), new("Blue", 2)]));

        Assert.Equal(
            [new EnumMetadataMemberLayout("Red", 1, new(100, 3, 8)), new EnumMetadataMemberLayout("Blue", 2, new(120, 4, 8))],
            members);
    }

    [Fact]
    public void WithoutNamesInThePayloadNoNameStorageIsLookedUp()
    {
        _state.Strings["Red"] = new StringLayout(100, 3, 8);

        var members = new EnumMemberLayouter(_state).Layout(Pending(1, EnumMetadataPayload.Values, members: [new("Red", 1)]));

        Assert.Equal([new EnumMetadataMemberLayout("Red", 1, new(0, 0, 0))], members);
    }

    [Fact]
    public void ANameWithoutStaticStorageIsRejectedByName()
    {
        var failure = Assert.Throws<CompilerException>(() => new EnumMemberLayouter(_state).Layout(
            Pending(1, EnumMetadataPayload.Names, members: [new("Missing", 1)])));

        Assert.Equal(DiagnosticCode.RuntimeContract, failure.Diagnostic.Code);
        Assert.Contains("'Missing'", failure.Message);
    }

    // Raw values are the width-normalized bits, so ascending raw order is desktop order for signed and unsigned enums;
    // aliases of one value stay in declaration order.
    [Fact]
    public void MembersAreOrderedByRawValueKeepingDeclarationOrderForAliases()
    {
        var members = new EnumMemberLayouter(_state).Layout(Pending(
            1,
            EnumMetadataPayload.Values,
            members: [new("High", ulong.MaxValue), new("Second", 5), new("Low", 0), new("First", 5), new("Third", 5)]));

        Assert.Equal(["Low", "Second", "First", "Third", "High"], members.Select(member => member.Name));
    }
}
