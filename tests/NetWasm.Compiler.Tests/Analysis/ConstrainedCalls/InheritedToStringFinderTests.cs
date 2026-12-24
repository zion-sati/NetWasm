// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class InheritedToStringFinderTests
{
    private static readonly MethodDefinitionModel Helper = Method(40, 41, "ValueTypeToString", isStatic: true, arity: 1);
    private readonly RecordingTypes _types = new(Holder());
    private readonly FixedBuilder _instances = new((method, _, _) => Instance(method, Named("RuntimeHelpers")));

    private static TypeDefinitionModel Holder() =>
        new(Key(41), "System.Runtime.CompilerServices", "RuntimeHelpers", false, [], [Method(42, 41, "ValueTypeToString").Key, Helper.Key, Method(43, 41, "Other", arity: 1).Key]);

    private static MapMethods Methods() =>
        new(Method(42, 41, "ValueTypeToString"), Helper, Method(43, 41, "Other", arity: 1));

    private InheritedToStringFinder Create(string declaringType = "System.ValueType") =>
        new(_types, Methods(), new NamedSymbols(declaringType), _instances);

    private static ConstrainedCallSite Site(
        bool isValueType = true, bool isEnum = false, bool isStatic = false, string name = "ToString", CliTypeIdentity? parameter = null) =>
        ConstrainedFixtures.Site(
            concrete: Type(100, isValueType, isEnum: isEnum),
            implementation: Method(11, 12, name, isStatic, parameter: parameter));

    [Theory]
    [InlineData("System.Object")]
    [InlineData("System.ValueType")]
    public void FindsTheByReferenceHelperForAValueTypesInheritedToString(string declaringType)
    {
        var site = Site();

        var found = Create(declaringType).Find(site);

        Assert.Equal(Helper.Key, found!.Definition.Key);
        Assert.Equal(["System.Runtime.CompilerServices.RuntimeHelpers"], _types.Asked);
        var built = Assert.Single(_instances.Built);
        Assert.Empty(built.TypeArguments);
        Assert.Equal([site.ConstrainedType], built.MethodArguments.ToArray());
    }

    [Theory]
    [InlineData(false, false, false, "ToString")]
    [InlineData(true, true, false, "ToString")]
    [InlineData(true, false, true, "ToString")]
    [InlineData(true, false, false, "Equals")]
    public void FindsNothingForAMethodThatIsNotAValueTypesInstanceToString(bool isValueType, bool isEnum, bool isStatic, string name)
    {
        var found = Create().Find(Site(isValueType, isEnum, isStatic, name));

        Assert.Null(found);
        Assert.Empty(_types.Asked);
    }

    [Fact]
    public void FindsNothingForAToStringThatTakesAParameter() =>
        Assert.Null(Create().Find(Site(parameter: IntType)));

    [Fact]
    public void FindsNothingForAToStringTheValueTypeOverrides()
    {
        Assert.Null(Create("Fixtures.Own").Find(Site()));
        Assert.Empty(_types.Asked);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var methods = Methods();
        var symbols = new NamedSymbols("T");

        Assert.Throws<ArgumentNullException>(() => new InheritedToStringFinder(null!, methods, symbols, _instances));
        Assert.Throws<ArgumentNullException>(() => new InheritedToStringFinder(_types, null!, symbols, _instances));
        Assert.Throws<ArgumentNullException>(() => new InheritedToStringFinder(_types, methods, null!, _instances));
        Assert.Throws<ArgumentNullException>(() => new InheritedToStringFinder(_types, methods, symbols, null!));
    }
}
