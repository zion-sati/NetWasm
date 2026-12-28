// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;
using Code = (CilOperation Operation, CilOperand? Operand, int Height);

public sealed class UnusedCachedDelegateRuleTests
{
    private static readonly EntityKey Lambdas = new(Assembly, 0x02000021);
    private static readonly EntityKey Elsewhere = new(Assembly, 0x02000022);
    private static readonly EntityKey Cache = new(Assembly, 0x04000001);
    private static readonly EntityKey Own = new(Assembly, 0x04000002);
    private static readonly EntityKey Foreign = new(Assembly, 0x04000003);
    private static readonly MethodInstanceModel Lambda = Method("<Over>b__0_0", 50, 2, isStatic: false);
    private static readonly MethodInstanceModel Group = Method("Group", 51, 2);
    private static readonly Code Pop = Row(CilOperation.Pop, 1);

    [Fact]
    public void ADelegateNobodyTakesIsNotMade()
    {
        var body = Cached([Row(CilOperation.Nop, 1), Pop]);
        var facts = new Facts();

        var rewritten = facts.Rule().Rewrite(body);

        // The load stays: it can start the static constructor.
        Assert.Equal(
            [CilOperation.LoadStaticField, .. Enumerable.Repeat(CilOperation.Nop, 9), CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(body.Instructions[0], rewritten.Instructions[0]);
        Assert.All(rewritten.Instructions.Skip(1).Take(8), static nop => Assert.IsType<CilOperand.None>(nop.Operand));
        Assert.Equal((Cache, DelegateConstructor.CanonicalName, Lambda.CanonicalName), facts.Held.Single());
    }

    // Each one is judged by itself: the one the method passes on is made.
    [Fact]
    public void ADelegateSomebodyTakesIsMade()
    {
        var used = Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0));
        var body = Body(Method("Caller", 41, 0, returns: false),
            [.. Window(0), Pop, .. Window(10), used, .. Window(20), Pop, Row(CilOperation.Return, 0)]);

        var rewritten = new Facts().Rule().Rewrite(body);

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 21, 22, 23, 24, 25, 26, 27, 28],
            Enumerable.Range(0, body.Instructions.Length).Where(index => rewritten.Instructions[index] != body.Instructions[index]));
        var taken = Cached([used]);
        Assert.Same(taken, new Facts().Rule().Rewrite(taken));
    }

    [Theory]
    [InlineData("the target can be null")]
    [InlineData("another type keeps the target")]
    [InlineData("the target is an argument")]
    [InlineData("an instance method over null")]
    [InlineData("a field with a name of the program's own")]
    [InlineData("a field that holds other delegates")]
    [InlineData("a field loaded elsewhere")]
    [InlineData("the constructor is not known")]
    [InlineData("the method is not known")]
    [InlineData("nothing follows but a nop")]
    [InlineData("another instantiation keeps the target")]
    [InlineData("the target's type is not named the same way")]
    public void AnythingElseStays(string fact)
    {
        var facts = new Facts
        {
            IsSet = fact != "the target can be null",
            IsHeld = fact != "a field that holds other delegates",
            IsOnlyCached = fact != "a field loaded elsewhere",
            Name = fact == "a field with a name of the program's own" ? "s_cached" : "<>9__0_0",
        };
        var body = fact switch
        {
            "another type keeps the target" => Cached([Pop], target: Load(Foreign, 0)),
            "the target is an argument" => Cached([Pop], target: Argument(0, 0)),
            "an instance method over null" => Cached([Pop], target: Row(CilOperation.LoadNull, 0)),
            "the constructor is not known" => With(Cached([Pop]), 6, new CilOperand.None()),
            "the method is not known" => With(Cached([Pop]), 5, new CilOperand.None()),
            "nothing follows but a nop" => Body(Method("Caller", 41, 1, returns: false), [.. Window(0), Row(CilOperation.Nop, 1)]),
            "another instantiation keeps the target" => Generic(Square, Circle),
            "the target's type is not named the same way" => With(Cached([Pop]), 4, Instance(Own, Square)),
            _ => Cached([Pop]),
        };

        Assert.Same(body, facts.Rule().Rewrite(body));
    }

    // A static method may be over null, whatever the static object is.
    [Fact]
    public void AMethodGroupsDelegateGoesToo()
    {
        var body = Cached([Pop], target: Row(CilOperation.LoadNull, 0), method: Group);

        Assert.DoesNotContain(new Facts { IsSet = false }.Rule().Rewrite(body).Instructions, static instruction => instruction.Operation == CilOperation.NewObject);
    }

    [Fact]
    public void ALambdaOfAGenericTypeGoesWhereOneInstantiationKeepsBoth()
    {
        Assert.DoesNotContain(new Facts().Rule().Rewrite(Generic(Square, Square)).Instructions, static instruction => instruction.Operation == CilOperation.NewObject);
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var facts = new Facts();
        var (windows, entries) = (new CachedDelegateWindowFinder(), new NonFallthroughEntryFinder());
        Assert.Throws<ArgumentNullException>("windows", () => new UnusedCachedDelegateRule(null!, facts, facts, facts, facts, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("cachedFields", () => new UnusedCachedDelegateRule(windows, null!, facts, facts, facts, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("cachedReads", () => new UnusedCachedDelegateRule(windows, facts, null!, facts, facts, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("staticObjects", () => new UnusedCachedDelegateRule(windows, facts, facts, null!, facts, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("fields", () => new UnusedCachedDelegateRule(windows, facts, facts, facts, null!, Resolver.Instance, entries));
        Assert.Throws<ArgumentNullException>("calledMethods", () => new UnusedCachedDelegateRule(windows, facts, facts, facts, facts, null!, entries));
        Assert.Throws<ArgumentNullException>("entries", () => new UnusedCachedDelegateRule(windows, facts, facts, facts, facts, Resolver.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => facts.Rule().Rewrite(null!));
        Assert.Throws<ArgumentNullException>("body", () => windows.Find(null!, 0, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>("entered", () => windows.Find(Cached([Pop]), 0, null!));
    }

    private static CilMethodBody Cached(Code[] then, Code? target = null, MethodInstanceModel? method = null) =>
        Body(Method("Caller", 41, 1, returns: false), [.. Window(0, target, method), .. then, Row(CilOperation.Return, 0)]);

    // `ldsfld F; dup; brtrue L; pop; <target>; ldftn M; newobj D::.ctor; dup; stsfld F`, with L right after, at `start`.
    private static Code[] Window(int start, Code? target = null, MethodInstanceModel? method = null) =>
    [
        Load(Cache, 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(start + 9)), Row(CilOperation.Pop, 1),
        target ?? Load(Own, 0), Calls(CilOperation.LoadFunction, method ?? Lambda, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
        Row(CilOperation.Duplicate, 1), Row(CilOperation.StoreStaticField, 2, new CilOperand.Entity(Cache)),
    ];

    private static CilMethodBody Generic(CliTypeIdentity cache, CliTypeIdentity own) =>
        With(With(With(Cached([Pop]), 0, Instance(Cache, cache)), 8, Instance(Cache, cache)), 4, Instance(Own, own));

    private static CilMethodBody With(CilMethodBody body, int index, CilOperand operand) =>
        body with { Instructions = body.Instructions.SetItem(index, body.Instructions[index] with { Operand = operand }) };

    private static CilOperand.FieldInstance Instance(EntityKey field, CliTypeIdentity argument) =>
        new(new FieldInstanceModel(new Facts().GetField(field),
            CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Fixture", "<>c__0`1", false), [argument]), Object));

    private static Code Load(EntityKey field, int height) => Row(CilOperation.LoadStaticField, height, new CilOperand.Entity(field));

    private sealed class Facts : ICachedDelegateFieldClassifier, ICachedDelegateReadClassifier, IStaticObjectReader, IFieldRepository
    {
        internal bool IsSet { get; init; } = true;

        internal bool IsHeld { get; init; } = true;

        internal bool IsOnlyCached { get; init; } = true;

        internal string Name { get; init; } = "<>9__0_0";

        internal List<(EntityKey, string, string)> Held { get; } = [];

        internal UnusedCachedDelegateRule Rule() =>
            new(new CachedDelegateWindowFinder(), this, this, this, this, Resolver.Instance, new NonFallthroughEntryFinder());

        public bool HoldsOnly(CilOperand field, MethodInstanceModel constructor, MethodInstanceModel method)
        {
            Held.Add((CilOperands.FieldKey(field), constructor.CanonicalName, method.CanonicalName));
            return IsHeld;
        }

        public bool OnlyCaches(CilOperand field) => IsOnlyCached && CilOperands.FieldKey(field) == Cache;

        public bool IsAlwaysSet(EntityKey field) => IsSet;

        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, key == Foreign ? Elsewhere : Lambdas, key == Cache ? Name : "<>9", CliValueKind.ManagedReference, IsStatic: true);
    }
}
