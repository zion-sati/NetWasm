// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Wit.Bindings;

namespace NetWasm.Wit.Bindings.Tests;

public sealed class WitGeneratedMemberNamesTests
{
    private static readonly string[] ExpectedRecordFields =
        ["PointField_", "PointField"];

    private static readonly string[] ExpectedCaseTags =
        ["Tag", "TagCase", "XValue", "X"];

    private static readonly string[] ExpectedFactories =
        ["TagCase_", "TagCase", "XValueCase", "X"];

    private static readonly string?[] ExpectedPayloadProperties =
        [null, null, null, "XValue"];

    [Fact]
    public void VariantCaseNamedLikeVariantGetsCaseSuffix()
    {
        var names = WitGeneratedMemberNames.ForVariant(
            "Shape",
            [(Name: "Shape", HasPayload: false)],
            static name => name);

        Assert.Equal("ShapeCase", names.Factories[0]);
    }

    [Fact]
    public void VariantCaseNamedLikeTagEnumGetsCaseSuffix()
    {
        var names = WitGeneratedMemberNames.ForVariant(
            "Shape",
            [(Name: "ShapeTag", HasPayload: false)],
            static name => name);

        Assert.Equal("ShapeTagCase", names.CaseTags[0]);
    }

    [Fact]
    public void RecordFieldsKeepFreeNamesAndSuffixConflicts()
    {
        var names = WitGeneratedMemberNames.ForRecord(
            "Point",
            ["Point", "PointField"],
            static name => name);

        Assert.Equal(ExpectedRecordFields, names.Fields.ToArray());
    }

    [Fact]
    public void VariantNamesResolveFactoryAndPayloadCollisionsTogether()
    {
        var names = WitGeneratedMemberNames.ForVariant(
            "Shape",
            [
                (Name: "Tag", HasPayload: false),
                (Name: "TagCase", HasPayload: false),
                (Name: "XValue", HasPayload: false),
                (Name: "X", HasPayload: true),
            ],
            static name => name);

        Assert.Equal("Tag", names.TagProperty);
        Assert.Equal(ExpectedCaseTags, names.CaseTags.ToArray());
        Assert.Equal(ExpectedFactories, names.Factories.ToArray());
        Assert.Equal(ExpectedPayloadProperties, names.PayloadProperties.ToArray());
    }

    [Fact]
    public void VariantNamedTagRenamesTheTagProperty()
    {
        var names = WitGeneratedMemberNames.ForVariant(
            "Tag",
            [(Name: "Tag", HasPayload: false)],
            static name => name);

        Assert.Equal("Tag_", names.TagProperty);
        Assert.Equal("TagCase", names.Factories[0]);
    }
}