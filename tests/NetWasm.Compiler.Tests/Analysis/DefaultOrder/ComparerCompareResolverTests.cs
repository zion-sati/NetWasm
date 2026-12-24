// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DefaultOrder;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.DefaultOrder;

public sealed class ComparerCompareResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("ComparerFixture");
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Comparer = CliTypeIdentity.Named(Assembly, "Fixture", "IntComparer", true);
    private static readonly TypeDefinitionModel Interface = new(new(Assembly, 0x02000001), "System.Collections.Generic", "IComparer`1",
        false, [], [new(Assembly, 0x06000001), new(Assembly, 0x06000002)]);

    // IComparer<T>.Compare is dispatched as IComparer<element>.Compare(element, element) on the comparer's type.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void TheCompareDispatchReachesIsResolvedWhereItHasIL(bool dispatches, bool hasBody)
    {
        var implementation = new MethodInstanceModel(
            new(new(Assembly, 0x06000010), new(Assembly, 0x02000002), "Compare", false,
                MethodSignatureModel.Create(Int, Int, Int), hasBody ? 1 : 0),
            Comparer, [], MethodSignatureModel.Create(Int, Int, Int));
        var fixture = new Fixture(dispatches ? implementation : null);

        var resolved = new ComparerCompareResolver(fixture, fixture, fixture).Resolve(Comparer, Int);

        Assert.Equal(dispatches && hasBody ? implementation : null, resolved);
        var (declaration, receiver) = Assert.Single(fixture.Dispatched);
        Assert.Equal(Comparer, receiver);
        Assert.Equal("Compare", declaration.Definition.Name);
        Assert.Equal(Int, Assert.Single(declaration.DeclaringType.TypeArguments));
        Assert.Equal([Int, Int], declaration.Signature.ParameterSignatureTypes);
        Assert.Equal(["System.Collections.Generic.IComparer`1"], fixture.Found);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var fixture = new Fixture(null);
        var resolver = new ComparerCompareResolver(fixture, fixture, fixture);
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!, Int));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Comparer, null!));
    }

    private sealed class Fixture(MethodInstanceModel? implementation) : ITypeFinder, IMethodRepository, IDispatchTargetResolver
    {
        internal List<string> Found { get; } = [];

        internal List<(MethodInstanceModel, CliTypeIdentity)> Dispatched { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Found.Add(fullName);
            return Interface;
        }

        // The interface's methods: one of another name, then Compare(T, T).
        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, Interface.Key,
            key.MetadataToken == 0x06000001 ? "Other" : "Compare", false,
            MethodSignatureModel.Create(Int, CliTypeIdentity.GenericParameter(false, 0), CliTypeIdentity.GenericParameter(false, 0)), 0);

        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Dispatched.Add((declaration, receiver));
            return implementation is null ? null : new(receiver, implementation);
        }
    }
}
