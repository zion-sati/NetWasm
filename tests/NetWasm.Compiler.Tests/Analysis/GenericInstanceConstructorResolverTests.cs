// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static GenericCreationShapes;

public sealed class GenericInstanceConstructorResolverTests
{
    [Fact]
    public void ResolvesThePublicParameterlessConstructorOfTheClosedType()
    {
        var instances = new Instances();

        var constructor = Resolver(instances: instances).Resolve([Helper, Int32]);

        Assert.NotNull(constructor);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Helper, [Int32]), constructor.DeclaringType);
        Assert.Equal(ConstructorKey.MetadataToken, instances.Token);
        Assert.Equal([Int32], instances.Context!.Value.TypeArguments);
    }

    [Fact]
    public void ResolvesTheConstructorOfAClosedTypeOfTwoArguments()
    {
        var constructor = Resolver(arity: 2).Resolve([Pair, Int32, Text]);

        Assert.NotNull(constructor);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Pair, [Int32, Text]), constructor.DeclaringType);
    }

    public static TheoryData<string> Declined() =>
    [
        "constraints",
        "struct",
        "interface",
        "abstract",
        "arity",
        "open argument",
        "not named",
        "no public constructor",
        "constructor with parameters",
    ];

    // A type the compiler cannot construct is left to the method, which has no type to make at run time.
    [Theory]
    [MemberData(nameof(Declined))]
    public void ATypeTheCompilerCannotConstructIsNone(string reason)
    {
        var generic = reason == "not named" ? CliTypeIdentity.SzArray(Helper) : Helper;
        var argument = reason == "open argument" ? CliTypeIdentity.GenericParameter(false, 0) : Int32;
        var definition = Definition(arity: reason == "arity" ? 2 : 1) with
        {
            IsValueType = reason == "struct",
            IsInterface = reason == "interface",
            IsAbstract = reason == "abstract",
        };
        var constructor = reason switch
        {
            "no public constructor" => Constructor() with { IsPublic = false },
            "constructor with parameters" => Constructor() with
            {
                Signature = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4),
            },
            _ => Constructor(),
        };
        var resolver = new GenericInstanceConstructorResolver(
            new Symbols(), new Definitions(definition), new Methods(constructor), new Instances(), new Constraints(reason != "constraints"));

        Assert.Null(resolver.Resolve([generic, argument]));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var symbols = new Symbols();
        var definitions = new Definitions(Definition(1));
        var methods = new Methods(Constructor());
        var instances = new Instances();
        var constraints = new Constraints(true);

        Assert.Throws<ArgumentNullException>(() => new GenericInstanceConstructorResolver(null!, definitions, methods, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceConstructorResolver(symbols, null!, methods, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceConstructorResolver(symbols, definitions, null!, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceConstructorResolver(symbols, definitions, methods, null!, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceConstructorResolver(symbols, definitions, methods, instances, null!));
    }

    private static GenericInstanceConstructorResolver Resolver(int arity = 1, Instances? instances = null) =>
        new GenericInstanceConstructorResolver(
            new Symbols(), new Definitions(Definition(arity)), new Methods(Constructor()), instances ?? new Instances(), new Constraints(true));
}
