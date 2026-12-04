// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// The methods no return of which is null, on validated bodies: what each shape proves, what each refuses, and how a
// refused method refuses the methods that need it.
public sealed class NonNullReturnFinderTests
{
    [Fact]
    public void FactoriesLiteralsArraysAndTheirCallersReturnNoNull()
    {
        var made = Method(1);
        var literal = Method(2);
        var array = Method(3);
        var cast = Method(4);
        var local = Method(5);
        var arms = Method(6, parameters: [Int32]);
        var joined = Method(7, parameters: [Int32]);
        var mixed = Method(8);
        var throws = Method(9);
        var recursive = Method(10, parameters: [Int32]);
        var dead = Method(11);
        var action = Method(12, returns: Void);
        var equal = Method(13, parameters: [Int32]);
        var otherBlock = Method(14);
        var bodies = new[]
        {
            Body(made, [New(Owner), Ret()]),
            Body(literal, [(CilOperation.LoadString, new CilOperand.UserString("x")), Ret()]),
            Body(array, [Int(3), (CilOperation.NewArray, new CilOperand.TypeIdentity(Object)), Ret()]),
            Body(cast, [Call(made), (CilOperation.CastClass, new CilOperand.TypeIdentity(Owner)), Ret()]),
            Body(local, [New(Owner), (CilOperation.StoreLocal, new CilOperand.Index(0)), (CilOperation.LoadLocal, new CilOperand.Index(0)),
                Ret()], locals: [Object]),
            // An integer's test says nothing of a reference, and each arm returns one.
            Body(arms, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), New(Owner), Ret(), Call(literal), Ret()]),
            // The arms' values meet on the stack at one ret, needing what each needs.
            Body(joined, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), Call(made), Branch(CilOperation.Branch, 5), Call(literal), Ret()]),
            // Arms that each make one meet needing nothing more.
            Body(equal, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), New(Owner), Branch(CilOperation.Branch, 5), New(Owner), Ret()]),
            // A value type's construction and a void call leave the reference below them as it was.
            Body(mixed, [New(Owner), Int(1), Int(2), New(Pair, [Int32, Int32]), Pop(), Call(action), Ret()]),
            Body(throws, [New(Owner), (CilOperation.Throw, null)]),
            // Recursion does not hide what each return is: the deepest call returns what needs nothing.
            Body(recursive, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), New(Owner), Ret(), Arg(0), Int(1), (CilOperation.Subtract, null),
                Call(recursive), Ret()]),
            // The ret after a ret never runs.
            Body(dead, [New(Owner), Ret(), (CilOperation.LoadNull, null), Ret()]),
            Body(action, [Ret()]),
            // A local stored in one block holds what it was given in the next.
            Body(otherBlock, [New(Owner), StoreLocal(0), Branch(CilOperation.Branch, 3), LoadLocal(0), Ret()], locals: [Object]),
        };

        Assert.Equal(Names(made, literal, array, cast, local, arms, joined, mixed, throws, recursive, dead, equal, otherBlock), Find(bodies));
    }

    // `cached ??= Create()` returns what its test found not null or what the factory made; `brfalse` finds it on the
    // edge it does not take. A test of another copy of the field, or a branch to the next instruction, finds nothing.
    [Fact]
    public void ACachingGetterReturnsWhatItTestedOrMade()
    {
        var factory = Method(1);
        var cached = Method(2);
        var other = Method(3);
        var copy = Method(4);
        var next = Method(5);
        var bodies = new[]
        {
            Body(factory, [New(Owner), Ret()]),
            Body(cached, [Load(), Dup(), Branch(CilOperation.BranchIfTrue, 7), Pop(), Call(factory), Dup(), (CilOperation.StoreStaticField, Field),
                Ret()]),
            Body(other, [Load(), Dup(), Branch(CilOperation.BranchIfFalse, 4), Ret(), Pop(), Call(factory), Ret()]),
            Body(copy, [Load(), Branch(CilOperation.BranchIfTrue, 4), New(Owner), Ret(), Load(), Ret()]),
            Body(next, [Load(), Dup(), Branch(CilOperation.BranchIfTrue, 3), Ret()]),
        };

        Assert.Equal(Names(factory, cached, other), Find(bodies));
    }

    [Fact]
    public void ReturnsThatMayBeNullAreRefused()
    {
        var none = Method(1);
        var parameter = Method(2, parameters: [Object]);
        var field = Method(3);
        var oneArm = Method(4, parameters: [Int32]);
        var caller = Method(5);
        var bodiless = Method(6, rva: 0);
        var bodilessCaller = Method(7);
        var intrinsic = Method(8);
        var intrinsicCaller = Method(9);
        var integer = Method(10, returns: Int32);
        var addressed = Method(12);
        var unresolved = Method(13, name: "Unresolved");
        var unresolvedCaller = Method(14);
        var twoRefused = Method(15, parameters: [Int32]);
        var nullFirst = Method(16, parameters: [Int32]);
        var nullSecond = Method(17, parameters: [Int32]);
        var query = Method(18);
        var bodies = new[]
        {
            Body(none, [(CilOperation.LoadNull, null), Ret()]),
            Body(parameter, [Arg(0), Ret()]),
            Body(field, [Load(), Ret()]),
            Body(oneArm, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), New(Owner), Ret(), (CilOperation.LoadNull, null), Ret()]),
            Body(caller, [Call(none), Ret()]),
            Body(bodilessCaller, [Call(bodiless), Ret()]),
            Body(intrinsic, [New(Owner), Ret()]),
            Body(intrinsicCaller, [Call(intrinsic), Ret()]),
            // A query the compiler answers from the whole program returns no fact about its calls.
            Body(query, [New(Owner), Ret()]),
            Body(integer, [Int(1), Ret()]),
            // A local whose address is taken may change through it.
            Body(addressed, [New(Owner), (CilOperation.StoreLocal, new CilOperand.Index(0)), (CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
                Pop(), (CilOperation.LoadLocal, new CilOperand.Index(0)), Ret()], locals: [Object]),
            // A call the resolver does not know pushes a value not known.
            Body(unresolvedCaller, [Call(unresolved), Ret()]),
            Body(twoRefused, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), Call(none), Ret(), Call(bodiless), Ret()]),
            // Arms meeting at one ret, one of them null, whichever arrives first.
            Body(nullFirst, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), New(Owner), Branch(CilOperation.Branch, 5),
                (CilOperation.LoadNull, null), Ret()]),
            Body(nullSecond, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), (CilOperation.LoadNull, null), Branch(CilOperation.Branch, 5),
                New(Owner), Ret()]),
        };

        Assert.Empty(Find(bodies, intrinsics: [intrinsic.Definition.Key], queries: [query.Definition.Key]));
    }

    // A method needing a refused one is refused, once, however many refused methods it needs.
    [Fact]
    public void ARefusedMethodRefusesEveryMethodThatNeedsIt()
    {
        var missing = Method(1, rva: 0);
        var needsMissing = Method(2);
        var needsRefused = Method(3);
        var alsoNeedsRefused = Method(4);
        var needsBoth = Method(5, parameters: [Int32]);
        var made = Method(6);
        var bodies = new[]
        {
            Body(needsMissing, [Call(missing), Ret()]),
            Body(needsRefused, [Call(needsMissing), Ret()]),
            Body(alsoNeedsRefused, [Call(needsMissing), Ret()]),
            Body(needsBoth, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), Call(needsMissing), Ret(), Call(needsRefused), Ret()]),
            Body(made, [New(Owner), Ret()]),
        };

        Assert.Equal(Names(made), Find(bodies));
    }

    public static TheoryData<string, bool> Sites => new()
    {
        { "every target makes one", true },
        { "a target returns null", false },
        { "no site", false },
        { "the shared object dispatch", false },
        { "declared on object", false },
        { "more targets than are followed", false },
        { "no target", false },
    };

    [Theory]
    [MemberData(nameof(Sites))]
    public void AVirtualCallReturnsNoNullWhereEveryTargetOfItsSiteReturnsNone(string shape, bool returnsNoNull)
    {
        var declaration = Method(1, isStatic: false, isVirtual: true, owner: shape == "declared on object" ? Object : Owner);
        var caller = Method(2, parameters: [Object]);
        var count = shape switch
        {
            "more targets than are followed" => NonNullValueFlow.MaximumSources + 1,
            "no target" => 0,
            _ => 2,
        };
        var targets = Enumerable.Range(0, count).Select(index => Method(100 + index, isStatic: false, isVirtual: true)).ToArray();
        var bodies = targets.Select((target, index) => Body(target,
                [shape == "a target returns null" && index == 1 ? (CilOperation.LoadNull, null) : New(Owner), Ret()]))
            .Append(Body(caller, [Arg(0), (CilOperation.CallVirtual, new CilOperand.MethodInstance(declaration)), Ret()]))
            .ToArray();
        var sites = shape == "no site"
            ? []
            : new Dictionary<string, DispatchCallSiteModel>
            {
                [Site(caller, 1)] = new(caller.CanonicalName, 1, declaration,
                [.. targets.Select(target => new DispatchTargetModel(Owner, target))])
                { SharesObjectDispatch = shape == "the shared object dispatch" }
            };

        Assert.True(returnsNoNull == Find(bodies, sites).Contains(caller.CanonicalName), shape);
    }

    // Two values that each need fewer methods than are followed can meet needing more; the met value is then not known.
    // Each arm calls a site of its own with half the limit's targets and one more.
    [Fact]
    public void ValuesThatMeetNeedingTooManyMethodsAreRefused()
    {
        var declaration = Method(1, isStatic: false, isVirtual: true);
        var caller = Method(2, parameters: [Object, Int32]);
        var half = NonNullValueFlow.MaximumSources / 2 + 1;
        var first = Enumerable.Range(0, half).Select(index => Method(100 + index, isStatic: false, isVirtual: true)).ToArray();
        var second = Enumerable.Range(0, half).Select(index => Method(200 + index, isStatic: false, isVirtual: true)).ToArray();
        var call = (CilOperation.CallVirtual, (CilOperand?)new CilOperand.MethodInstance(declaration));
        var bodies = first.Concat(second).Select(target => Body(target, [New(Owner), Ret()]))
            .Append(Body(caller, [Arg(1), Branch(CilOperation.BranchIfTrue, 5), Arg(0), call, Branch(CilOperation.Branch, 7), Arg(0), call, Ret()]))
            .ToArray();
        var sites = new Dictionary<string, DispatchCallSiteModel>
        {
            [Site(caller, 3)] = new(caller.CanonicalName, 3, declaration, [.. first.Select(target => new DispatchTargetModel(Owner, target))]),
            [Site(caller, 6)] = new(caller.CanonicalName, 6, declaration, [.. second.Select(target => new DispatchTargetModel(Owner, target))]),
        };

        var found = Find(bodies, sites);

        Assert.DoesNotContain(caller.CanonicalName, found);
        Assert.Equal(half * 2, found.Length);
    }

    // A handler no edge followed here enters starts with nothing known, as does a block only its endfinally leads to.
    [Fact]
    public void AHandlerStartsWithNothingKnown()
    {
        var method = Method(1);
        var body = Body(method,
            [New(Owner), (CilOperation.StoreLocal, new CilOperand.Index(0)), (CilOperation.Leave, new CilOperand.BranchTarget(4)),
                (CilOperation.EndFinally, null), New(Owner), Ret()],
            locals: [Object],
            regions: [new(CilExceptionRegionKind.Finally, 0, 3, 3, 1, null, null)]);

        Assert.Equal(Names(method), Find([body]));
    }

    [Fact]
    public void RejectsMissingInputsAndAStackItsValidationDoesNotHold()
    {
        Assert.Throws<ArgumentNullException>(() => new NonNullReturnFinder(null!, new Intrinsics([]), new Queries([])));
        Assert.Throws<ArgumentNullException>(() => new NonNullReturnFinder(Flow(), null!, new Queries([])));
        Assert.Throws<ArgumentNullException>(() => new NonNullReturnFinder(Flow(), new Intrinsics([]), null!));
        Assert.Throws<ArgumentNullException>(() => Finder([]).Find(null!, ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        Assert.Throws<ArgumentNullException>(() => Finder([]).Find([], null!));
        var method = Method(1);
        var valid = Body(method, [(CilOperation.LoadNull, null), Ret()]);
        var wrong = new ManagedMethodBody(method, valid.ControlFlow with
        {
            InstructionEntryStacks = valid.ControlFlow.InstructionEntryStacks.SetItem(0, [CliValueKind.ManagedReference]),
        });

        Assert.Throws<InvalidOperationException>(() => Finder([]).Find([wrong], ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
    }

    // A call's result comes from its callee where the call is direct, from its site's targets where it dispatches, and
    // from what is not known where the site is not listed, is shared with object's dispatch or declared on object, or the
    // call is constrained.
    [Fact]
    public void ACallsResultComesFromItsCalleeOrItsSitesTargets()
    {
        var caller = Method(1);
        var direct = Method(2, isStatic: false);
        var declaration = Method(3, isStatic: false, isVirtual: true);
        var onObject = Method(4, isStatic: false, isVirtual: true, owner: Object);
        var target = Method(5, isStatic: false, isVirtual: true);
        var call = new CilInstruction(0, 1, CilOperation.Call, new CilOperand.MethodInstance(declaration));
        var virtualCall = new CilInstruction(1, 2, CilOperation.CallVirtual, new CilOperand.MethodInstance(declaration));
        var constrained = new CilInstruction(0, 1, CilOperation.Constrained, new CilOperand.TypeIdentity(Owner));
        var sites = new Dictionary<string, DispatchCallSiteModel>
        {
            [Site(caller, 1)] = new(caller.CanonicalName, 1, declaration, [new(Owner, target)]),
            [Site(caller, 2)] = new(caller.CanonicalName, 2, onObject, [new(Owner, target)]),
            [Site(caller, 3)] = new(caller.CanonicalName, 3, declaration, [new(Owner, target)]) { SharesObjectDispatch = true },
        };

        Assert.Equal(declaration.CanonicalName, Assert.Single(NonNullCalls.Sources(caller, [call], 0, declaration, sites)!.Value));
        Assert.Equal(direct.CanonicalName, Assert.Single(NonNullCalls.Sources(caller, [virtualCall with { Offset = 9 }], 0, direct, sites)!.Value));
        Assert.Equal(target.CanonicalName, Assert.Single(NonNullCalls.Sources(caller, [virtualCall], 0, declaration, sites)!.Value));
        Assert.Equal(target.CanonicalName, Assert.Single(NonNullCalls.Sources(caller, [call, virtualCall], 1, declaration, sites)!.Value));
        Assert.Null(NonNullCalls.Sources(caller, [constrained, virtualCall], 1, declaration, sites));
        // A constrained call of a static virtual method runs the type argument's own; one of a method that is not
        // virtual runs that method.
        Assert.Null(NonNullCalls.Sources(caller, [constrained, call with { Offset = 1 }], 1, declaration, sites));
        Assert.Equal(direct.CanonicalName,
            Assert.Single(NonNullCalls.Sources(caller, [constrained, virtualCall with { Offset = 9 }], 1, direct, sites)!.Value));
        Assert.Null(NonNullCalls.Sources(caller, [virtualCall with { Offset = 2 }], 0, onObject, sites));
        Assert.Null(NonNullCalls.Sources(caller, [virtualCall with { Offset = 3 }], 0, declaration, sites));
        Assert.Null(NonNullCalls.Sources(caller, [virtualCall with { Offset = 4 }], 0, declaration, sites));
        var nonNull = new NonNullCalls(ImmutableHashSet.Create(target.CanonicalName), sites);
        Assert.True(nonNull.Returns(caller, [virtualCall], 0, declaration));
        Assert.False(nonNull.Returns(caller, [call], 0, declaration));
        Assert.False(nonNull.Returns(caller, [virtualCall with { Offset = 4 }], 0, declaration));
        Assert.Empty(NonNullCalls.None.Methods);
        Assert.Same(sites, nonNull.Sites);
        Assert.Empty(nonNull.WithoutSites().Sites);
        Assert.Equal(nonNull.Methods, nonNull.WithoutSites().Methods);
        Assert.False(nonNull.WithoutSites().Returns(caller, [virtualCall], 0, declaration));
        Assert.True(nonNull.Proves(ImmutableHashSet.Create(target.CanonicalName)));
        Assert.True(nonNull.Proves(ImmutableHashSet<string>.Empty));
        Assert.False(nonNull.Proves(ImmutableHashSet.Create(declaration.CanonicalName)));
        Assert.False(nonNull.Proves(null));
        Assert.Throws<ArgumentNullException>(() => new NonNullCalls(null!, sites));
        Assert.Throws<ArgumentNullException>(() => new NonNullCalls(ImmutableHashSet<string>.Empty, null!));
    }

    private static string[] Find(ManagedMethodBody[] bodies, IReadOnlyDictionary<string, DispatchCallSiteModel>? sites = null,
        EntityKey[]? intrinsics = null, EntityKey[]? queries = null) =>
        [.. Finder(intrinsics ?? [], queries ?? []).Find(bodies, sites ?? ImmutableDictionary<string, DispatchCallSiteModel>.Empty).Methods
            .Order(StringComparer.Ordinal)];

    private static NonNullReturnFinder Finder(EntityKey[] intrinsics, EntityKey[]? queries = null) =>
        new(Flow(), new Intrinsics([.. intrinsics]), new Queries([.. queries ?? []]));

    private sealed class Queries(HashSet<EntityKey> queries) : IProgramFactQueries
    {
        public bool IsQuery(MethodDefinitionModel method) => queries.Contains(method.Key);
    }

    private static string[] Names(params MethodInstanceModel[] methods) =>
        [.. methods.Select(static method => method.CanonicalName).Order(StringComparer.Ordinal)];
}
