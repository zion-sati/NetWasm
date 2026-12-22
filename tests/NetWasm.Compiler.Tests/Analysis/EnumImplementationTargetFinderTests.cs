// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstrainedFixtures;

// An enum's methods are System.Enum's: its method implementations are looked up for the enum.
public sealed class EnumImplementationTargetFinderTests
{
    private readonly TypeTable _types = new(Type(9, "System", "Enum", false));
    private readonly Implementations _implementations = new();

    private static readonly MethodDefinitionModel Declaration = Method(1, "M", Signature(Int));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new EnumImplementationTargetFinder(
            missing == 0 ? null! : _types, missing == 1 ? null! : _implementations));

    [Fact]
    public void RejectsAMissingRequest() => Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));

    [Fact]
    public void ATypeThatIsNoEnumHasNoImplementationsToLookUp()
    {
        var request = Request(Type(1, "", "Plain", true), Declaration);

        Assert.Empty(Finder().Find(request));
        Assert.Empty(_types.Asked);
        Assert.Null(_implementations.AskedType);
    }

    [Fact]
    public void AnEnumIsLookedUpOnSystemEnum()
    {
        var found = Method(2, "Body", Signature(Int));
        _implementations.Answer = [found];
        var request = Request(Type(1, "", "Color", true, isEnum: true), Declaration);

        Assert.Equal([found], Finder().Find(request));
        Assert.Equal(["System.Enum"], _types.Asked);
        Assert.Equal(CliTypeIdentity.Named(Assembly, "System", "Enum", false), _implementations.AskedType);
        Assert.Same(request, _implementations.AskedRequest);
    }

    private EnumImplementationTargetFinder Finder() => new(_types, _implementations);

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
