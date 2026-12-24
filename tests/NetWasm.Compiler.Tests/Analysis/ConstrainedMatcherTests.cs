// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// Whether a candidate is the call's signature, and whether it has the call's stack kinds.
public sealed class ConstrainedMatcherTests
{
    private readonly ConstrainedSignatureMatcher _exact = new();
    private readonly ConstrainedStackMatcher _stack = new();

    private static readonly MethodDefinitionModel Declaration = Method(1, "M", Signature(Int, RefA));

    [Fact]
    public void ACandidateOfTheCallsSignatureMatches() =>
        Assert.True(_exact.Matches(Method(2, "M", Signature(Int, RefA)), Request(Type(1, "", "T", true), Declaration)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADifferentParameterOrResultDoesNotMatch(bool result)
    {
        var candidate = result ? Method(2, "M", Signature(Long, RefA)) : Method(2, "M", Signature(Int, RefB));

        Assert.False(_exact.Matches(candidate, Request(Type(1, "", "T", true), Declaration)));
    }

    [Fact]
    public void ADeclarationOfTheRequestsMethodAndSignatureMatches() =>
        Assert.True(_exact.Matches(Instance(Declaration), Request(Type(1, "", "T", true), Declaration)));

    [Fact]
    public void ADeclarationOfAnotherMethodDoesNotMatch() =>
        Assert.False(_exact.Matches(Instance(Method(9, "M", Signature(Int, RefA))), Request(Type(1, "", "T", true), Declaration)));

    [Fact]
    public void ADeclarationOfADifferentSignatureDoesNotMatch() =>
        Assert.False(_exact.Matches(Instance(Declaration), Request(Type(1, "", "T", true), Declaration, call: Signature(Long, RefA))));

    // Another reference type has the call's stack kind but not its signature.
    [Fact]
    public void ACandidateOfTheSameStackKindsMatchesByStackKind()
    {
        var request = Request(Type(1, "", "T", true), Declaration);
        var candidate = Method(2, "M", Signature(Int, RefB));

        Assert.False(_exact.Matches(candidate, request));
        Assert.True(_stack.Matches(candidate, request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ADifferentStackKindParameterResultOrCountDoesNotMatchByStackKind(int shape)
    {
        var candidate = shape switch
        {
            0 => Method(2, "M", Signature(Int, Int)),
            1 => Method(2, "M", Signature(Long, RefA)),
            _ => Method(2, "M", Signature(Int, RefA, RefA)),
        };

        Assert.False(_stack.Matches(candidate, Request(Type(1, "", "T", true), Declaration)));
    }
}
