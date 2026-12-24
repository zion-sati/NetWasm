// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;
using static NetWasm.Compiler.ComponentModel.Tests.Catalogs.WitWorkerFixtures;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// The types of the closure as the contract names them: by ID in order, each with its name and the interface that owns it,
// where a name is unique within its owner.
public sealed class WitWorkerTypeDefinerTests
{
    private readonly WitWorkerTypeDefiner _definer = new(new Owners());

    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        Assert.Throws<ArgumentNullException>(() => new WitWorkerTypeDefiner(null!));
        Assert.Throws<ArgumentNullException>(() => _definer.Define(null!, []));
    }

    [Fact]
    public void NoTypesAreNoDefinitions() =>
        Assert.Empty(_definer.Define(Document([]), []));

    [Fact]
    public void TypesAreDefinedInIdOrderWithTheirNamesKindsAndOwners()
    {
        var document = Document([
            Type(0, "item", "{\"type\":\"u8\"}", 0),
            Type(1, "other", "{\"type\":0}", 1),
            Type(2, null, "{\"list\":1}"),
        ]);

        var definitions = _definer.Define(document, [2, 0, 1]);

        Assert.Equal([0, 1, 2], definitions.Select(definition => definition.Id));
        Assert.Equal(["item", "other", null], definitions.Select(definition => definition.Name));
        Assert.Equal(["{\"type\":\"u8\"}", "{\"type\":0}", "{\"list\":1}"], definitions.Select(definition => definition.Kind.GetRawText()));
        Assert.Equal([new("interface", "owner:first"), new("interface", "owner:second"), null], definitions.Select(definition => definition.Owner));
    }

    [Fact]
    public void AnUnnamedTypeNeedsNoOwnerAndMayHaveOne()
    {
        var definitions = _definer.Define(Document([Type(0, null, "{\"list\":1}", 1), Type(1, null, "{\"list\":0}")]), [0, 1]);

        Assert.Equal([new("interface", "owner:second"), null], definitions.Select(definition => definition.Owner));
    }

    [Fact]
    public void ANameMayRepeatUnderAnotherOwner()
    {
        var document = Document([Type(0, "item", "{\"type\":\"u8\"}", 0), Type(1, "item", "{\"type\":0}", 1)]);

        Assert.Equal(2, _definer.Define(document, [0, 1]).Length);
    }

    [Fact]
    public void ANamedTypeWithoutAnInterfaceOwnerIsRejected() =>
        Invalid(() => _definer.Define(Document([Type(0, "item", "{\"type\":\"u8\"}")]), [0]), "supported interface owner");

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void AnOwnerThatIsNotInTheDocumentIsRejected(int owner) =>
        Invalid(() => _definer.Define(Document([Type(0, "item", "{\"type\":\"u8\"}", owner)]), [0]), "unknown owner");

    [Fact]
    public void AMissingOwnerDefinitionIsRejected()
    {
        var document = Document([Type(0, "item", "{\"type\":\"u8\"}", 0)]) with { Interfaces = [null!] };

        Invalid(() => _definer.Define(document, [0]), "unknown owner");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ABlankNameIsRejected(string name) =>
        Invalid(() => _definer.Define(Document([Type(0, name, "{\"type\":\"u8\"}", 0)]), [0]), "named type identity");

    [Fact]
    public void ANameRepeatedUnderOneOwnerIsRejected() =>
        Invalid(() => _definer.Define(Document([
            Type(0, "item", "{\"type\":\"u8\"}", 0), Type(1, "item", "{\"type\":0}", 0),
        ]), [0, 1]), "duplicated");

    private sealed class Owners : IWitInterfaceSpecifierFormatter
    {
        public string Format(WitInterface definition) => "owner:" + definition.Name;
    }
}
