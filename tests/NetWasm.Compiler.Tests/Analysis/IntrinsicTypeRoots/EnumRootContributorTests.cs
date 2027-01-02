// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

public sealed class EnumRootContributorTests
{
    private static readonly TypeDefinitionModel Definition =
        RootShapes.Definition("Color", true) with { IsEnum = true, EnumUnderlyingType = RootShapes.Integer };
    private static readonly TypeDefinitionModel Open = Definition with { GenericArity = 1 };
    private static readonly CliTypeIdentity OpenKind = RootShapes.Named("Kind", true);
    private static readonly CliTypeIdentity ClosedKind = CliTypeIdentity.GenericInstantiation(OpenKind, [RootShapes.Integer]);

    private readonly RecordedArrays _arrays = new();
    private readonly GivenEnums _enums = new((RootShapes.Color, Definition), (OpenKind, Open), (ClosedKind, Open));

    [Fact]
    public void NamesNeedAStringArray()
    {
        RootShapes.Contribute(new EnumNameRootContributor(_arrays), RootShapes.Sources(new(EnumNames: true)));
        Assert.Equal([RootShapes.Text], _arrays.Elements);
    }

    // An open enum has no instances, so only its underlying type's array is kept.
    [Fact]
    public void ValuesByTypeNeedTheEnumsArraysAndTheirUnderlyingTypes()
    {
        var roots = RootShapes.Contribute(new EnumTypeRootContributor(_enums, _arrays),
            RootShapes.Sources(new(TypeBasedEnumValues: true), types: [RootShapes.Color, RootShapes.Point, OpenKind, ClosedKind]));

        Assert.Equal([RootShapes.Color, RootShapes.Integer, RootShapes.Integer, ClosedKind, RootShapes.Integer], _arrays.Elements);
        Assert.Empty(roots.AllocatedTypes);
    }

    [Fact]
    public void AnEnumMadeFromANumberIsBoxed()
    {
        var roots = RootShapes.Contribute(new EnumTypeRootContributor(_enums, _arrays),
            RootShapes.Sources(new(BoxEnums: true), types: [RootShapes.Color, RootShapes.Point, OpenKind, ClosedKind]));

        Assert.Equal([RootShapes.Color, ClosedKind], roots.RuntimeTypes);
        Assert.Equal(roots.RuntimeTypes, roots.AllocatedTypes);
        Assert.Empty(_arrays.Elements);
    }

    // An open enum has an underlying type of its own too.
    [Fact]
    public void TheUnderlyingTypeOfEveryEnumCanBeAskedFor()
    {
        var roots = RootShapes.Contribute(new EnumUnderlyingRootContributor(_enums),
            RootShapes.Sources(new(EnumUnderlyingTypes: true), types: [RootShapes.Color, RootShapes.Point, OpenKind]));

        Assert.Equal([RootShapes.Integer], roots.RuntimeTypes);
        Assert.Empty(roots.AllocatedTypes);
    }

    [Fact]
    public void AGenericCallNeedsTheArrayOfItsOneEnum()
    {
        RootShapes.Contribute(new GenericEnumValueRootContributor(_enums, _arrays), RootShapes.Sources(new(EnumValues: true)));
        Contribute(
            RootShapes.Method("InternalGetValues", RootShapes.Color), RootShapes.Method("InternalGetValues"),
            RootShapes.Method("InternalGetValues", ClosedKind), RootShapes.Method("InternalGetValuesAsUnderlyingType", RootShapes.Color));

        Assert.Equal([RootShapes.Color, ClosedKind, RootShapes.Integer], _arrays.Elements);
    }

    [Theory]
    [InlineData("two")]
    [InlineData("no enum")]
    [InlineData("open")]
    public void AGenericCallOfAnythingElseFails(string shape)
    {
        var method = RootShapes.Method("InternalGetValues", shape switch
        {
            "two" => [RootShapes.Color, RootShapes.Color],
            "no enum" => [RootShapes.Point],
            _ => [OpenKind],
        });

        var failure = Assert.Throws<CompilerException>(() => Contribute(method));

        Assert.Equal(DiagnosticCode.RuntimeContract, failure.Diagnostic.Code);
        Assert.Contains(method.CanonicalName, failure.Message, StringComparison.Ordinal);
    }

    private void Contribute(params MethodInstanceModel[] methods) => new GenericEnumValueRootContributor(_enums, _arrays)
        .Contribute(RootShapes.Sources(new(EnumValues: true), enumValues: methods), new());
}
