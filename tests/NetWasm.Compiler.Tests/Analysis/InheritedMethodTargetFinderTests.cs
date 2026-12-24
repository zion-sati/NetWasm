// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// The methods an enum or a value type inherits that the call names, over fakes of the matchers.
public sealed class InheritedMethodTargetFinderTests
{
    private readonly FixedMatchers _matchers = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new InheritedMethodTargetFinder(
            missing == 0 ? null! : new TypeTable(), missing == 1 ? null! : new MethodTable(),
            missing == 2 ? null! : _matchers, missing == 3 ? null! : _matchers));

    [Fact]
    public void RejectsAMissingRequest() => Assert.Throws<ArgumentNullException>(() => Finder(new TypeTable()).Find(null!));

    [Fact]
    public void AnEnumInheritsFromSystemEnum()
    {
        var declaration = Method(1, "ToString", Signature(RefA));
        var inherited = Method(2, "ToString", Signature(RefA));
        _matchers.Exact.Add(inherited.Key);
        var types = new TypeTable(Type(9, "System", "Enum", false, methods: [inherited]));

        var found = Finder(types, inherited).Find(Request(Type(1, "", "Color", true, isEnum: true), declaration));

        Assert.Equal([inherited], found);
        Assert.Equal(["System.Enum"], types.Asked);
    }

    [Theory]
    [InlineData("Equals")]
    [InlineData("GetHashCode")]
    [InlineData("ToString")]
    public void AValueTypeInheritsObjectsMethodsFromSystemValueType(string name)
    {
        var declaration = Method(1, name, Signature(Int));
        var inherited = Method(2, name, Signature(Int));
        _matchers.Exact.Add(inherited.Key);
        var types = new TypeTable(Type(9, "System", "ValueType", false, methods: [inherited]));

        Assert.Equal([inherited], Finder(types, inherited).Find(Request(Type(1, "", "Point", true), declaration)));
        Assert.Equal(["System.ValueType"], types.Asked);
    }

    [Theory]
    [InlineData("CompareTo", false, true)]
    [InlineData("Equals", true, true)]
    [InlineData("Equals", false, false)]
    public void OtherMethodsAndReferenceTypesInheritNothingToLookUp(string name, bool isStatic, bool valueType)
    {
        var declaration = Method(1, name, Signature(Int), isStatic: isStatic);
        var types = new TypeTable();

        Assert.Empty(Finder(types).Find(Request(Type(1, "", "T", valueType), declaration)));
        Assert.Empty(types.Asked);
    }

    [Fact]
    public void ANameKindOrArityThatDiffersIsNotFound()
    {
        var declaration = Method(1, "Equals", Signature(Int));
        MethodDefinitionModel[] others =
        [
            Method(2, "Other", Signature(Int)),
            Method(3, "Equals", Signature(Int), isStatic: true),
            Method(4, "Equals", Signature(Int), arity: 1),
        ];
        foreach (var other in others) _matchers.Exact.Add(other.Key);
        var types = new TypeTable(Type(9, "System", "ValueType", false, methods: others));

        Assert.Empty(Finder(types, others).Find(Request(Type(1, "", "Point", true), declaration)));
    }

    [Fact]
    public void AMethodListedTwiceIsFoundOnce()
    {
        var declaration = Method(1, "Equals", Signature(Int));
        var inherited = Method(2, "Equals", Signature(Int));
        _matchers.Exact.Add(inherited.Key);
        var types = new TypeTable(Type(9, "System", "ValueType", false, methods: [inherited, inherited]));

        Assert.Single(Finder(types, inherited).Find(Request(Type(1, "", "Point", true), declaration)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void StackKindsMatchOnlyForADeclarationWithNoBody(bool declarationHasBody, int found)
    {
        var declaration = Method(1, "Equals", Signature(Int), body: declarationHasBody);
        var inherited = Method(2, "Equals", Signature(Int));
        _matchers.Stack.Add(inherited.Key);
        var types = new TypeTable(Type(9, "System", "ValueType", false, methods: [inherited]));

        Assert.Equal(found, Finder(types, inherited).Find(Request(Type(1, "", "Point", true), declaration)).Length);
    }

    [Fact]
    public void AnExactMatchIsPreferredToStackKindMatches()
    {
        var declaration = Method(1, "Equals", Signature(Int), body: false);
        var exact = Method(2, "Equals", Signature(Int));
        var byStack = Method(3, "Equals", Signature(Int));
        _matchers.Exact.Add(exact.Key);
        _matchers.Stack.Add(byStack.Key);
        var types = new TypeTable(Type(9, "System", "ValueType", false, methods: [exact, byStack]));

        Assert.Equal([exact], Finder(types, exact, byStack).Find(Request(Type(1, "", "Point", true), declaration)));
    }

    private InheritedMethodTargetFinder Finder(TypeTable types, params MethodDefinitionModel[] methods) =>
        new(types, new MethodTable(methods), _matchers, _matchers);
}
