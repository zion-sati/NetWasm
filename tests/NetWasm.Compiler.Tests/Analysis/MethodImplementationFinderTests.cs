// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// The bodies a type's method implementations give the call's declaration, over fakes of the implementations and the matcher.
public sealed class MethodImplementationFinderTests
{
    private readonly Implementations _implementations = new();
    private readonly FixedMatchers _matchers = new();

    private static readonly MethodDefinitionModel Declaration = Method(1, "M", Signature(Int));
    private static readonly CliTypeIdentity Implementer = CliTypeIdentity.Named(Assembly, "", "Implementer", false);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new MethodImplementationFinder(
            missing == 0 ? null! : _implementations, missing == 1 ? null! : _matchers));

    [Fact]
    public void RejectsMissingArguments()
    {
        var request = Request(Type(1, "", "T", true), Declaration);

        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, request));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(Implementer, null!));
    }

    [Fact]
    public void TheBodiesOfTheMatchingDeclarationsAreFound()
    {
        var matching = Method(2, "Body", Signature(Int));
        var other = Method(3, "Other", Signature(Int));
        _implementations.Mappings = [new(Instance(matching), Instance(Declaration)), new(Instance(other), Instance(Method(9, "X", Signature(Int))))];
        _matchers.Declarations.Add(Declaration.Key);

        var found = Finder().Find(Implementer, Request(Type(1, "", "T", true), Declaration));

        Assert.Equal([matching], found);
        Assert.Equal(Implementer, _implementations.Asked);
    }

    [Fact]
    public void ABodyImplementingTheDeclarationTwiceIsFoundOnce()
    {
        var body = Method(2, "Body", Signature(Int));
        _implementations.Mappings = [new(Instance(body), Instance(Declaration)), new(Instance(body), Instance(Declaration))];
        _matchers.Declarations.Add(Declaration.Key);

        Assert.Single(Finder().Find(Implementer, Request(Type(1, "", "T", true), Declaration)));
    }

    [Fact]
    public void NoMatchingDeclarationFindsNothing()
    {
        _implementations.Mappings = [new(Instance(Method(2, "Body", Signature(Int))), Instance(Declaration))];

        Assert.Empty(Finder().Find(Implementer, Request(Type(1, "", "T", true), Declaration)));
    }

    private MethodImplementationFinder Finder() => new(_implementations, _matchers);

    private sealed class Implementations : IMethodImplementationResolver
    {
        public ImmutableArray<MethodImplementationInstanceModel> Mappings { get; set; } = [];

        public CliTypeIdentity? Asked { get; private set; }

        public ImmutableArray<MethodImplementationInstanceModel> GetMethodImplementations(CliTypeIdentity type)
        {
            Asked = type;
            return Mappings;
        }
    }
}
