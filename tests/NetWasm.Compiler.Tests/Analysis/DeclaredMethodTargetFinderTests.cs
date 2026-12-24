// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// The methods the concrete type declares that the call names, over fakes of the matchers.
public sealed class DeclaredMethodTargetFinderTests
{
    private readonly FixedMatchers _matchers = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new DeclaredMethodTargetFinder(
            missing == 0 ? null! : new MethodTable(), missing == 1 ? null! : _matchers, missing == 2 ? null! : _matchers));

    [Fact]
    public void RejectsAMissingRequest() => Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));

    [Fact]
    public void AnExactSignatureMatchIsFound()
    {
        var declaration = Method(1, "M", Signature(Int));
        var candidate = Method(2, "M", Signature(Int));
        _matchers.Exact.Add(candidate.Key);

        Assert.Equal([candidate], Finder(candidate).Find(Request(Type(1, "", "T", true, methods: [candidate]), declaration)));
    }

    [Fact]
    public void ANameKindOrArityThatDiffersIsNotFound()
    {
        var declaration = Method(1, "M", Signature(Int));
        MethodDefinitionModel[] others =
        [
            Method(2, "Other", Signature(Int)),
            Method(3, "M", Signature(Int), isStatic: true),
            Method(4, "M", Signature(Int), arity: 1),
        ];
        foreach (var other in others) _matchers.Exact.Add(other.Key);

        Assert.Empty(Finder(others).Find(Request(Type(1, "", "T", true, methods: others), declaration)));
    }

    // C# emits every implicit implementation of a virtual or interface method virtual: a non-virtual one only hides it.
    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 1)]
    public void AVirtualDeclarationIsImplementedOnlyByAVirtualMethod(bool declaredVirtual, bool candidateVirtual, int found)
    {
        var declaration = Method(1, "M", Signature(Int), isVirtual: declaredVirtual);
        var candidate = Method(2, "M", Signature(Int), isVirtual: candidateVirtual);
        _matchers.Exact.Add(candidate.Key);

        Assert.Equal(found, Finder(candidate).Find(Request(Type(1, "", "T", true, methods: [candidate]), declaration)).Length);
    }

    [Fact]
    public void AStaticCandidateIsImplementedWhateverTheDeclarationIs()
    {
        var declaration = Method(1, "M", Signature(Int), isStatic: true, isVirtual: true);
        var candidate = Method(2, "M", Signature(Int), isStatic: true);
        _matchers.Exact.Add(candidate.Key);

        Assert.Single(Finder(candidate).Find(Request(Type(1, "", "T", true, methods: [candidate]), declaration)));
    }

    [Fact]
    public void AMethodListedTwiceIsFoundOnce()
    {
        var declaration = Method(1, "M", Signature(Int));
        var candidate = Method(2, "M", Signature(Int));
        _matchers.Exact.Add(candidate.Key);

        Assert.Single(Finder(candidate).Find(Request(Type(1, "", "T", true, methods: [candidate, candidate]), declaration)));
    }

    // Without an exact implementation, an abstract declaration is matched by stack kinds; one with a body is a default
    // implementation, which a stack kind match must not take for an overload of another signature.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void StackKindsMatchOnlyForADeclarationWithNoBody(bool declarationHasBody, int found)
    {
        var declaration = Method(1, "M", Signature(Int), body: declarationHasBody);
        var candidate = Method(2, "M", Signature(Int));
        _matchers.Stack.Add(candidate.Key);

        Assert.Equal(found, Finder(candidate).Find(Request(Type(1, "", "T", true, methods: [candidate]), declaration)).Length);
    }

    [Fact]
    public void AnExactMatchIsPreferredToStackKindMatches()
    {
        var declaration = Method(1, "M", Signature(Int), body: false);
        var exact = Method(2, "M", Signature(Int));
        var byStack = Method(3, "M", Signature(Int));
        _matchers.Exact.Add(exact.Key);
        _matchers.Stack.Add(byStack.Key);

        Assert.Equal([exact], Finder(exact, byStack).Find(Request(Type(1, "", "T", true, methods: [exact, byStack]), declaration)));
    }

    [Fact]
    public void AStackKindMatchListedTwiceIsFoundOnce()
    {
        var declaration = Method(1, "M", Signature(Int), body: false);
        var candidate = Method(2, "M", Signature(Int));
        _matchers.Stack.Add(candidate.Key);

        Assert.Single(Finder(candidate).Find(Request(Type(1, "", "T", true, methods: [candidate, candidate]), declaration)));
    }

    private DeclaredMethodTargetFinder Finder(params MethodDefinitionModel[] methods) => new(new MethodTable(methods), _matchers, _matchers);
}
