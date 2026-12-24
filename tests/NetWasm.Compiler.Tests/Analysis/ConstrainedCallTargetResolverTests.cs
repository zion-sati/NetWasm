// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// The target of a constrained call: what the first place to look that offers one gives, over fakes of the places.
public sealed class ConstrainedCallTargetResolverTests
{
    private readonly Finder _first = new();
    private readonly Finder _second = new();

    [Fact]
    public void ConstructorRejectsMissingFinders() => Assert.Throws<ArgumentNullException>(() => new ConstrainedCallTargetResolver(null!));

    [Fact]
    public void RejectsAMissingRequest() => Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!));

    [Fact]
    public void TheFirstPlaceThatOffersATargetGivesIt()
    {
        var target = Method(5, "Body", Signature(Int));
        _first.Answer = [target];
        _second.Answer = [Method(6, "Later", Signature(Int))];

        Assert.Same(target, Resolver().Resolve(Request(Type(1, "", "T", true), Method(1, "M", Signature(Int)))));
        Assert.Equal(0, _second.Calls);
    }

    [Fact]
    public void APlaceThatOffersNothingLeavesItToTheNext()
    {
        var target = Method(6, "Later", Signature(Int));
        _second.Answer = [target];
        var request = Request(Type(1, "", "T", true), Method(1, "M", Signature(Int)));

        Assert.Same(target, Resolver().Resolve(request));
        Assert.Same(request, _first.AskedRequest);
        Assert.Same(request, _second.AskedRequest);
    }

    [Fact]
    public void MoreThanOneTargetIsAnAmbiguity()
    {
        _first.Answer = [Method(5, "A", Signature(Int)), Method(6, "B", Signature(Int))];

        var failure = Assert.Throws<CompilerException>(() => Resolver().Resolve(Request(Type(1, "", "T", true), Method(1, "M", Signature(Int)))));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, failure.Diagnostic.Code);
        Assert.Contains("constrained call target 'M' on", failure.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("did not resolve uniquely", failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    // With no target found, a declaration that has a body, or is on a reference type, is its own target.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void NoTargetLeavesTheDeclarationItselfWhereItHasABodyOrIsOnAReferenceType(bool hasBody, bool valueType)
    {
        var declaration = Method(1, "M", Signature(Int), body: hasBody);

        Assert.Same(declaration, Resolver().Resolve(Request(Type(1, "", "T", valueType), declaration)));
    }

    [Fact]
    public void NoTargetForABodilessDeclarationOnAValueTypeIsAFailure()
    {
        var declaration = Method(1, "M", Signature(Int), body: false);

        var failure = Assert.Throws<CompilerException>(() => Resolver().Resolve(Request(Type(1, "", "T", true), declaration)));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, failure.Diagnostic.Code);
    }

    private ConstrainedCallTargetResolver Resolver() => new([_first, _second]);

    private sealed class Finder : IConstrainedTargetFinder
    {
        public ImmutableArray<MethodDefinitionModel> Answer { get; set; } = [];

        public int Calls { get; private set; }

        public ConstrainedCallTargetRequest? AskedRequest { get; private set; }

        public ImmutableArray<MethodDefinitionModel> Find(ConstrainedCallTargetRequest request)
        {
            Calls++;
            AskedRequest = request;
            return Answer;
        }
    }
}
