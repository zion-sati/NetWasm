// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class ObjectCreationMethodResolverTests
{
    private static readonly EntityKey ObjectKey = new(Assembly, 0x02000010);
    private static readonly MethodDefinitionModel ClassConstructor = Definition(1, ".cctor", isStatic: true);
    private static readonly MethodDefinitionModel Constructor = Definition(2, ".ctor", isStatic: false);
    private static readonly MethodDefinitionModel ToText = Definition(3, "ToString", isStatic: false);

    // Asked once, since every class is created with the same method.
    [Fact]
    public void AClassIsCreatedWithObjectsConstructorNamedAsItsOwn()
    {
        var program = new Program(ToText, ClassConstructor, Constructor);
        var resolver = new ObjectCreationMethodResolver(program, program);

        var pair = resolver.Resolve(Pair);
        var other = resolver.Resolve(Other);

        Assert.Equal((Constructor, Pair, true), (pair.Definition, pair.DeclaringType, pair.CreatesOnly));
        Assert.Equal((Constructor, Other, true), (other.Definition, other.DeclaringType, other.CreatesOnly));
        Assert.Equal(["System.Object"], program.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var program = new Program(Constructor);
        Assert.Throws<ArgumentNullException>(() => new ObjectCreationMethodResolver(null!, program));
        Assert.Throws<ArgumentNullException>(() => new ObjectCreationMethodResolver(program, null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectCreationMethodResolver(program, program).Resolve(null!));
    }

    private static MethodDefinitionModel Definition(int token, string name, bool isStatic) =>
        new(new(Assembly, 0x06000000 + token), ObjectKey, name, isStatic, MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1);

    private sealed class Program(params MethodDefinitionModel[] methods) : ITypeFinder, IMethodRepository
    {
        public List<string> Asked { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked.Add(fullName);
            return new(ObjectKey, "System", "Object", false, [], [.. methods.Select(static method => method.Key)]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => methods.Single(method => method.Key == key);
    }
}
