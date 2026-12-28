// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

// `class Outer<T> { class Inner<U> { void Over<V>() } }`: Inner, whose type parameters are T and U, holds Cache<T, U, V>, which is
// nested private and keeps the delegate of a lambda of Over in F, over the object in Own. Each instantiation has an F of its own.
public sealed class GenericDelegateFieldClassifierTests
{
    private static readonly EntityKey Inner = new(Assembly, 0x02000020);
    private static readonly EntityKey Cache = new(Assembly, 0x02000021);
    private static readonly EntityKey F = new(Assembly, 0x04000020);
    private static readonly EntityKey Own = new(Assembly, 0x04000021);
    private static readonly CliTypeIdentity CacheType = CliTypeIdentity.Named(Assembly, "Fixture", "Cache`3", false);
    private static readonly CliTypeIdentity T = CliTypeIdentity.GenericParameter(method: false, 0);
    private static readonly CliTypeIdentity U = CliTypeIdentity.GenericParameter(method: false, 1);
    private static readonly CliTypeIdentity V = CliTypeIdentity.GenericParameter(method: true, 0);
    private static readonly CliTypeIdentity W = CliTypeIdentity.GenericParameter(method: true, 1);

    // The lambda's method is that of the instantiation the field is of, whichever argument differs: Outer's, Inner's or the method's.
    [Fact]
    public void EachInstantiationHoldsItsOwnLambda()
    {
        var classifier = Classifier(Over([T, U, V], [T, U, V]));

        Assert.True(Holds(classifier, [Square, Circle, Point], [Square, Circle, Point]));
        Assert.True(Holds(classifier, [Point, Point, Point], [Point, Point, Point]));
        Assert.False(Holds(classifier, [Square, Circle, Point], [Circle, Circle, Point]));
        Assert.False(Holds(classifier, [Square, Circle, Point], [Square, Square, Point]));
        Assert.False(Holds(classifier, [Square, Circle, Point], [Square, Circle, Mode]));
        Assert.False(Holds(classifier, [Square, Circle, Point], [Circle, Square, Point]));
        Assert.False(classifier.HoldsOnly(Field([Square, Circle, Point]), Method(".ctor", 73, 2, isStatic: false, declaringType: Square, returns: false),
            Lambda([Square, Circle, Point])));
    }

    // A lambda may name the type's parameters in another order, and in types of its own.
    [Fact]
    public void ALambdaIsInstantiatedAsTheWriteNamesIt()
    {
        var swapped = Classifier(Over([T, U, V], [U, T, V]));
        Assert.True(Holds(swapped, [Square, Circle, Point], [Circle, Square, Point]));
        Assert.False(Holds(swapped, [Square, Circle, Point], [Square, Circle, Point]));

        var arrays = Classifier(Over([T, U, V], [T, U, V], lambdaArguments: [CliTypeIdentity.SzArray(V)]));
        Assert.True(Holds(arrays, [Square, Circle, Point], [Square, Circle, Point], [CliTypeIdentity.SzArray(Point)]));
        Assert.False(Holds(arrays, [Square, Circle, Point], [Square, Circle, Point], [CliTypeIdentity.SzArray(Circle)]));
    }

    // Two methods write the field, each through parameters it numbers its own way.
    [Fact]
    public void WritesAreComparedInTheTermsOfTheFieldsType()
    {
        Assert.True(Holds(Classifier(Over([T, U, V], [T, U, V]), Over([T, U, W], [T, U, W], token: 81)), [Square, Circle, Point], [Square, Circle, Point]));
        Assert.True(Holds(Classifier(Over([T, U, V], [T, U, V]), Over([U, T, V], [U, T, V], token: 81)), [Square, Circle, Point], [Square, Circle, Point]));
        Assert.False(Holds(Classifier(Over([T, U, V], [T, U, V]), Over([T, U, V], [U, T, V], token: 81)), [Square, Circle, Point], [Square, Circle, Point]));
    }

    [Fact]
    public void AWriteOfSomeInstantiationsOnlyHoldsNothingKnown()
    {
        ImmutableArray<CliTypeIdentity>[] owners =
        [
            [T, T, V], [T, U, U], [T, U, Point], [CliTypeIdentity.SzArray(T), U, V],
            [T, U, CliTypeIdentity.GenericParameter(method: true, 2)], [CliTypeIdentity.GenericParameter(method: false, 2), U, V],
        ];
        Assert.All(owners, owner => Assert.False(Holds(Classifier(Over(owner, owner)), [Point, Point, Point], [Point, Point, Point])));

        // The lambda is made for a parameter the field's type does not have.
        Assert.False(Holds(Classifier(Over([T, U, V], [T, U, V], lambdaArguments: [W])), [Square, Circle, Point], [Square, Circle, Point], [Point]));
        // A reader that is not instantiated names no type.
        Assert.False(Holds(Classifier(Over([T, U, V], [T, U, V])), [T, U, V], [T, U, V]));
        Assert.False(Classifier(Over([T, U, V], [T, U, V])).HoldsOnly(Field([Square, Circle, Point]), DelegateConstructor,
            Lambda([Square, Circle, Point]) with { MethodArguments = [V] }));
    }

    // The lambda's `this` is the object the same instantiation keeps, or null for a method group.
    [Theory]
    [InlineData("null", true)]
    [InlineData("own", true)]
    [InlineData("another's", false)]
    [InlineData("a local's", false)]
    [InlineData("entered", false)]
    public void TheDelegateIsMadeOverItsOwnInstantiationsObject(string target, bool holds)
    {
        var write = Over([T, U, V], [T, U, V], target: target switch
        {
            "null" => Row(CilOperation.LoadNull, 0),
            "another's" => Row(CilOperation.LoadStaticField, 0, Instance(Own, [U, T, V])),
            "a local's" => Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)),
            _ => Row(CilOperation.LoadStaticField, 0, Instance(Own, [T, U, V])),
        }, entered: target == "entered");

        Assert.Equal(holds, Holds(Classifier(write), [Square, Circle, Point], [Square, Circle, Point]));
    }

    [Theory]
    [InlineData("its address is taken")]
    [InlineData("another write is not of a new delegate")]
    [InlineData("a body cannot be read")]
    [InlineData("code outside the nest can name it")]
    [InlineData("an accessor returns it")]
    public void WhatDeclinesAFieldDeclinesAGenericTypesToo(string fact)
    {
        var other = Generic("Other", 82);
        var program = new Program([Over([T, U, V], [T, U, V])])
        {
            IsNameable = fact == "code outside the nest can name it",
            IsExposed = fact == "an accessor returns it",
        };
        switch (fact)
        {
            case "its address is taken":
                program.Add(Body(other, Row(CilOperation.LoadStaticFieldAddress, 0, Instance(F, [T, U, V])), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)));
                break;
            case "another write is not of a new delegate":
                program.Add(Body(other, Row(CilOperation.LoadNull, 0), Row(CilOperation.StoreStaticField, 1, Instance(F, [T, U, V])), Row(CilOperation.Return, 0)));
                break;
            case "a body cannot be read":
                program.AddUnreadable(other);
                break;
        }

        Assert.False(Holds(program.Classifier(), [Square, Circle, Point], [Square, Circle, Point]));
    }

    // A closure of a generic method keeps the delegate it makes over itself.
    [Fact]
    public void AGenericClosureHoldsADelegateOverItself()
    {
        var closure = Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0));
        var program = new Program([Body(Generic("Over", 80), closure, Row(CilOperation.LoadLocal, 1, new CilOperand.Index(0)),
            Calls(CilOperation.LoadFunction, Lambda([T, U, V]), 2), Calls(CilOperation.NewObject, DelegateConstructor, 3),
            Row(CilOperation.StoreField, 2, Instance(F, [T, U, V])), Row(CilOperation.Return, 0))]);

        Assert.True(Holds(program.Classifier(), [Square, Circle, Point], [Square, Circle, Point]));
        Assert.False(Holds(program.Classifier(), [Square, Circle, Point], [Square, Square, Point]));
    }

    private static bool Holds(CachedDelegateFieldClassifier classifier, ImmutableArray<CliTypeIdentity> field, ImmutableArray<CliTypeIdentity> lambda,
        ImmutableArray<CliTypeIdentity> lambdaArguments = default) =>
        classifier.HoldsOnly(Field(field), DelegateConstructor, Lambda(lambda, lambdaArguments));

    private static CachedDelegateFieldClassifier Classifier(params CilMethodBody[] writers) => new Program(writers).Classifier();

    private static CilOperand.FieldInstance Field(ImmutableArray<CliTypeIdentity> arguments) => Instance(F, arguments);

    private static CilOperand.FieldInstance Instance(EntityKey field, ImmutableArray<CliTypeIdentity> arguments) =>
        new CilOperand.FieldInstance(new FieldInstanceModel(new Fields().GetField(field), CliTypeIdentity.GenericInstantiation(CacheType, arguments), Object));

    private static MethodInstanceModel Lambda(ImmutableArray<CliTypeIdentity> owner, ImmutableArray<CliTypeIdentity> arguments = default) =>
        Method("<Over>b__0", 90, 2, declaringType: CliTypeIdentity.GenericInstantiation(CacheType, owner)) with { MethodArguments = arguments.IsDefault ? [] : arguments };

    // A method of Inner with two type parameters of its own.
    private static MethodInstanceModel Generic(string name, int token) =>
        Method(name, token, 0, returns: false, facts: static definition => definition with { DeclaringType = Inner, GenericArity = 2 });

    // `target; ldftn Cache<lambda>::M<arguments>; newobj D::.ctor; dup; stsfld Cache<owner>::F; pop; ret`.
    private static CilMethodBody Over(ImmutableArray<CliTypeIdentity> owner, ImmutableArray<CliTypeIdentity> lambda, int token = 80,
        ImmutableArray<CliTypeIdentity> lambdaArguments = default, (CilOperation, CilOperand?, int)? target = null, bool entered = false) =>
        Body(Generic("Over", token),
        [
            target ?? Row(CilOperation.LoadStaticField, 0, Instance(Own, owner)), Calls(CilOperation.LoadFunction, Lambda(lambda, lambdaArguments), 1),
            Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.Duplicate, 1), Row(CilOperation.StoreStaticField, 2, Instance(F, owner)),
            Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0),
            .. entered ? new (CilOperation, CilOperand?, int)[] { Row(CilOperation.LoadNull, 0), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(1)) } : [],
        ]);

    private sealed class Program(CilMethodBody[] bodies) : ICalleeMethodBodyReader, ITypeRepository, IMethodRepository, IUnsafeAccessorFieldExposure
    {
        private readonly Dictionary<EntityKey, CilMethodBody> _bodies = bodies.ToDictionary(static body => body.Method.Key);
        private readonly List<MethodDefinitionModel> _methods = [.. bodies.Select(static body => body.Method)];

        internal bool IsNameable { get; init; }

        internal bool IsExposed { get; init; }

        internal void Add(CilMethodBody body)
        {
            _bodies.Add(body.Method.Key, body);
            _methods.Add(body.Method);
        }

        internal void AddUnreadable(MethodInstanceModel method) => _methods.Add(method.Definition);

        internal CachedDelegateFieldClassifier Classifier() =>
            new(new CachedDelegateNestReader(new Fields(), this, this, new NestedTypeResolver([GetTypeDefinition(Inner), GetTypeDefinition(Cache)]), this, this, Resolver.Instance, new NonFallthroughEntryFinder(), new CachedDelegateWindowFinder()));

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", key.ToString(), false, [], key == Inner ? [.. _methods.Select(static method => method.Key)] : [])
            {
                Attributes = key == Inner ? 0x1 : IsNameable ? 0x2 : 0x3,
                DeclaringType = key == Inner ? null : Inner,
                GenericArity = key == Inner ? 2 : 3,
            };

        public MethodDefinitionModel GetMethod(EntityKey key) => _methods.First(method => method.Key == key);

        public bool Exposes(FieldInstanceModel field) => IsExposed;

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) => _bodies.TryGetValue(method.Key, out body);

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) => throw new NotSupportedException();
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new(key, Cache, key == F ? "<>9__0_0" : "<>9", CliValueKind.ManagedReference, IsStatic: true);
    }
}
