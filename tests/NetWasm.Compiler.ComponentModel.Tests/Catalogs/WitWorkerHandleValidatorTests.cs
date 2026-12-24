// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using static NetWasm.Compiler.ComponentModel.Tests.Catalogs.WitWorkerFixtures;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

// A handle among the types names a resource: a resource itself, or an alias that leads to one.
public sealed class WitWorkerHandleValidatorTests
{
    private readonly WitWorkerHandleValidator _validator = new();

    [Fact]
    public void ANullDocumentIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => _validator.Validate(null!, []));

    [Fact]
    public void NoTypesNeedNothingChecked() =>
        _validator.Validate(Document([]), []);

    [Theory]
    [InlineData("own")]
    [InlineData("borrow")]
    public void AHandleToAResourceIsValid(string kind) =>
        _validator.Validate(Document([Type(0, "token", "\"resource\"", 0), Type(1, null, "{\"handle\":{\"" + kind + "\":0}}")]), [0, 1]);

    [Fact]
    public void AHandleToAnAliasChainThatLeadsToAResourceIsValid()
    {
        var document = Document([
            Type(0, "token", "\"resource\"", 0),
            Type(1, "alias", "{\"type\":0}", 1),
            Type(2, "again", "{\"type\":1}", 1),
            Type(3, null, "{\"handle\":{\"own\":2}}"),
            Type(4, null, "{\"handle\":{\"borrow\":2}}"),
        ]);

        _validator.Validate(document, [3, 4]);
    }

    [Theory]
    [InlineData("{\"type\":\"u32\"}")]
    [InlineData("{\"record\":{\"fields\":[]}}")]
    [InlineData("{\"type\":1}")]
    public void AHandleToAnythingElseIsRejected(string target) =>
        Invalid(() => _validator.Validate(
            Document([Type(0, null, target), Type(1, null, "{\"handle\":{\"own\":0}}")]), [1]), "resource type");

    [Fact]
    public void OnlyTheTypesGivenAreChecked() =>
        _validator.Validate(Document([Type(0, null, "{\"type\":\"u32\"}"), Type(1, null, "{\"handle\":{\"own\":0}}")]), [0]);

    [Fact]
    public void KindsThatAreNoHandleAreLeftAlone() =>
        _validator.Validate(Document([Type(0, null, "\"resource\""), Type(1, null, "{\"list\":0}")]), [0, 1]);

    // Two handles to one target resolve it once.
    [Fact]
    public void ManyHandlesToOneResourceAreValid() =>
        _validator.Validate(Document([
            Type(0, null, "\"resource\"", 0),
            Type(1, null, "{\"handle\":{\"own\":0}}"),
            Type(2, null, "{\"handle\":{\"borrow\":0}}"),
        ]), [1, 2]);
}
