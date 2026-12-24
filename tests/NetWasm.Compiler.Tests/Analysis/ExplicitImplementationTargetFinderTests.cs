// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// Where a constrained type's own method implementations are looked for.
public sealed class ExplicitImplementationTargetFinderTests
{
    private readonly Implementations _implementations = new();

    private static readonly MethodDefinitionModel Declaration = Method(1, "M", Signature(Int));

    [Fact]
    public void ConstructorRejectsMissingFinder() =>
        Assert.Throws<ArgumentNullException>(() => new ExplicitImplementationTargetFinder(null!));

    [Fact]
    public void RejectsAMissingRequest() => Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));

    [Fact]
    public void ANamedConstrainedTypeIsLookedUpAsItIs()
    {
        var request = Request(Type(1, "N", "T", true), Declaration);
        var found = Method(2, "Body", Signature(Int));
        _implementations.Answer = [found];

        Assert.Equal([found], Finder().Find(request));
        Assert.Equal(request.ConstrainedType, _implementations.AskedType);
        Assert.Same(request, _implementations.AskedRequest);
    }

    // A primitive's implementations are on the concrete type that stands for it, at the primitive's stack kind.
    [Fact]
    public void APrimitiveConstrainedTypeIsLookedUpOnTheConcreteTypeThatStandsForIt()
    {
        var concrete = Type(1, "System", "Int32", true);
        var request = Request(concrete, Declaration, constrained: Int);

        Finder().Find(request);

        Assert.Equal(CliTypeIdentity.Named(Assembly, "System", "Int32", true, CliValueKind.I4), _implementations.AskedType);
    }

    private ExplicitImplementationTargetFinder Finder() => new(_implementations);

    private sealed class Implementations : IMethodImplementationFinder
    {
        public ImmutableArray<MethodDefinitionModel> Answer { get; set; } = [];

        public CliTypeIdentity? AskedType { get; private set; }

        public ConstrainedCallTargetRequest? AskedRequest { get; private set; }

        public ImmutableArray<MethodDefinitionModel> Find(CliTypeIdentity implementationType, ConstrainedCallTargetRequest request)
        {
            AskedType = implementationType;
            AskedRequest = request;
            return Answer;
        }
    }
}
