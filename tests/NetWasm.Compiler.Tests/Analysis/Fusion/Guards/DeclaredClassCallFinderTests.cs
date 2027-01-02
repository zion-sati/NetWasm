// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Guards;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Guards;

using static Constants.NonNullTestSupport;

public sealed class DeclaredClassCallFinderTests
{
    private static readonly CliTypeIdentity Sequence = CliTypeIdentity.Named(Assembly, "Fixture", "ISequence", false);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Fixture", "Shape", false);
    private static readonly MethodInstanceModel Declared = Asks(2, Sequence);
    private static readonly MethodInstanceModel Own = Asks(3, Owner);
    private readonly Analyzes _analyzes = new();
    private readonly Facts _facts = new();
    private readonly Targets _targets = new();
    private readonly Factories _factories = new();

    private static MethodInstanceModel Asks(int token, CliTypeIdentity owner, CliTypeIdentity? returns = null, bool isVirtual = true, params CliTypeIdentity[] parameters) =>
        Method(token, returns, parameters, isStatic: false, isVirtual: isVirtual, owner: owner);

    private DeclaredClassCallFinder Finder() => new(new Calls(), new Types(), _analyzes, _facts, _targets, _factories);

    private static CilMethodBody Calling(MethodInstanceModel method, CilOperation operation = CilOperation.CallVirtual) =>
        Body(Method(1, returns: Void, parameters: [Object]), [Arg(0), (operation, new CilOperand.MethodInstance(method)), Pop(), Ret()]).Body;

    [Fact]
    public void ACallOnAValueDeclaredAsAClassIsFoundWithThatClassesMethod()
    {
        var call = Assert.Single(Finder().Find(Calling(Declared)));

        Assert.Equal(new DeclaredClassCall(1, Owner, Own), call);
        Assert.Equal([1], _facts.Asked);
        Assert.Equal([(Declared, Owner)], _targets.Asked);
        Assert.Equal([Own], _factories.Asked);
    }

    // What is asked of a value costs a look at the whole body, so a call that cannot be one is not asked about.
    [Theory]
    [InlineData("a direct call")]
    [InlineData("a method that is not virtual")]
    [InlineData("a call of the class itself")]
    [InlineData("a call that gives a number")]
    [InlineData("a call with an argument")]
    [InlineData("a call no value returns from")]
    [InlineData("a constrained call")]
    public void ACallThatCannotBeOneIsNotAskedAbout(string why)
    {
        var body = why switch
        {
            "a direct call" => Calling(Declared, CilOperation.Call),
            "a method that is not virtual" => Calling(Asks(4, Sequence, isVirtual: false)),
            "a call of the class itself" => Calling(Asks(4, Owner)),
            "a call that gives a number" => Calling(Asks(4, Sequence, Int32)),
            "a call with an argument" => Body(Method(1, returns: Void, parameters: [Object]),
                [Arg(0), Arg(0), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Asks(4, Sequence, null, true, Object))), Pop(), Ret()]).Body,
            "a call no value returns from" => Body(Method(1, returns: Void, parameters: [Object]),
                [Arg(0), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Declared)), Pop(), Null(), (CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = true })]).Body,
            _ => Body(Method(1, returns: Void, parameters: [Object]),
                [Arg(0), StoreLocal(0), (CilOperation.LoadLocalAddress, new CilOperand.Index(0)), (CilOperation.Constrained, new CilOperand.TypeIdentity(Owner)),
                    (CilOperation.CallVirtual, new CilOperand.MethodInstance(Declared)), Pop(), Ret()], locals: [Owner]).Body,
        };

        Assert.Empty(Finder().Find(body));
        Assert.Equal(0, _analyzes.Count);
    }

    [Theory]
    [InlineData("nothing known")]
    [InlineData("the class for sure")]
    [InlineData("an interface")]
    [InlineData("a class with no objects")]
    [InlineData("a struct")]
    [InlineData("an array")]
    [InlineData("an array with bounds")]
    [InlineData("a type parameter")]
    [InlineData("no method of its own")]
    [InlineData("a method that makes nothing")]
    public void AnyOtherReceiverIsNot(string why)
    {
        _facts.Fact = why switch
        {
            "nothing known" => null,
            "the class for sure" => new(Owner, IsExact: true),
            "an interface" => new(Sequence, IsExact: false),
            "a class with no objects" => new(Shape, IsExact: false),
            "a struct" => new(Pair, IsExact: false),
            "an array" => new(CliTypeIdentity.SzArray(Object), IsExact: false),
            "an array with bounds" => new(CliTypeIdentity.Array(Object, 2), IsExact: false),
            "a type parameter" => new(CliTypeIdentity.GenericParameter(false, 0), IsExact: false),
            _ => _facts.Fact,
        };
        if (why == "no method of its own") _targets.Target = null;
        _factories.Answer = why != "a method that makes nothing";

        Assert.Empty(Finder().Find(Calling(Declared)));
    }

    [Fact]
    public void ABodyIsLookedAtOnceForAllItsCalls()
    {
        var call = (CilOperation.CallVirtual, (CilOperand?)new CilOperand.MethodInstance(Declared));

        Assert.Equal([1, 4], Finder().Find(Body(Method(1, returns: Void, parameters: [Object]), [Arg(0), call, Pop(), Arg(0), call, Pop(), Ret()]).Body).Select(static found => found.Index));
        Assert.Equal(1, _analyzes.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (calls, types) = (new Calls(), new Types());
        Assert.Throws<ArgumentNullException>(() => new DeclaredClassCallFinder(null!, types, _analyzes, _facts, _targets, _factories));
        Assert.Throws<ArgumentNullException>(() => new DeclaredClassCallFinder(calls, null!, _analyzes, _facts, _targets, _factories));
        Assert.Throws<ArgumentNullException>(() => new DeclaredClassCallFinder(calls, types, null!, _facts, _targets, _factories));
        Assert.Throws<ArgumentNullException>(() => new DeclaredClassCallFinder(calls, types, _analyzes, null!, _targets, _factories));
        Assert.Throws<ArgumentNullException>(() => new DeclaredClassCallFinder(calls, types, _analyzes, _facts, null!, _factories));
        Assert.Throws<ArgumentNullException>(() => new DeclaredClassCallFinder(calls, types, _analyzes, _facts, _targets, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private sealed class Types : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Assembly, 0x02000001), "Fixture", "Any", false, [], []) { IsInterface = identity.Equals(Sequence), IsAbstract = identity.Equals(Sequence) || identity.Equals(Shape) };
    }

    private sealed class Analyzes : ITypeFactBodyAnalyzer
    {
        internal int Count { get; private set; }

        public TypeFactBody Analyze(CilMethodBody body)
        {
            Count++;
            return new(body, null!, null!, ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty, new Dictionary<int, int>(), new Dictionary<int, CliTypeIdentity>());
        }
    }

    private sealed class Facts : IReferenceTypeFactReader
    {
        internal TypeFact? Fact { get; set; } = new(Owner, IsExact: false);

        internal List<int> Asked { get; } = [];

        public TypeFact? Read(TypeFactBody body, int consumer)
        {
            Asked.Add(consumer);
            return Fact;
        }

        public TypeFact? Read(TypeFactBody body, int consumer, int depth) => throw new NotSupportedException();
    }

    private sealed class Targets : IExactTargetResolver
    {
        internal MethodInstanceModel? Target { get; set; } = Own;

        internal List<(MethodInstanceModel Declaration, CliTypeIdentity Type)> Asked { get; } = [];

        public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Asked.Add((declaration, receiver));
            return Target;
        }
    }

    private sealed class Factories : IObjectFactoryClassifier
    {
        internal bool Answer { get; set; } = true;

        internal List<MethodInstanceModel> Asked { get; } = [];

        public bool Makes(MethodInstanceModel method)
        {
            Asked.Add(method);
            return Answer;
        }
    }
}
