// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Tests;

// The collaborators that answer an attribute query on a Type known only at run time: the Type-value classifier the
// provenance consults, the resolver adapter, the candidate selector, the dispatch builder and the reducer.
public sealed class RuntimeTypeAttributeQueryTests
{
    private static readonly AssemblyIdentity Assembly = new("RuntimeTypeQueries");
    private static readonly CliTypeIdentity TypeType = CliTypeIdentity.Named(Assembly, "System", "Type", false);
    private static readonly CliTypeIdentity DerivedType = CliTypeIdentity.Named(Assembly, "System", "RuntimeType", false);
    private static readonly CliTypeIdentity Marker = CliTypeIdentity.Named(Assembly, "Example", "MarkerAttribute", false);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Example", "Holder", false);
    private static readonly CliTypeIdentity Plain = CliTypeIdentity.Named(Assembly, "Example", "Plain", false);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Named(Assembly, "System", "Boolean", true);
    private static readonly AttributeQueryCall ManyCall = new(AttributeQueryOperation.GetMany, 3, 1, null, 2);

    [Fact]
    public void TypeValuesAreTypeAndTheClassesDerivedFromIt()
    {
        var relationships = new Relationships(DerivedType);
        var classifier = new AttributeTypeValueClassifier(relationships, TypeType);

        Assert.True(classifier.IsTypeValue(TypeType));
        Assert.True(classifier.IsTypeValue(DerivedType));
        Assert.False(classifier.IsTypeValue(Plain));
        Assert.False(classifier.IsTypeValue(CliTypeIdentity.SzArray(TypeType)));
        Assert.Equal([DerivedType, Plain], relationships.Asked);
        Assert.Throws<ArgumentNullException>(() => classifier.IsTypeValue(null!));
        Assert.Throws<ArgumentNullException>(() => new AttributeTypeValueClassifier(null!, TypeType));
        Assert.Throws<ArgumentNullException>(() => new AttributeTypeValueClassifier(relationships, null!));
    }

    [Fact]
    public void ARunTimeTypeTargetResolvesAsAClosedStandInAndKeepsNoTarget()
    {
        var inner = new StaticResolver { Answer = new(ManyCall, Holder, Marker, true) };
        var resolver = new RuntimeTypeAttributeQueryResolver(inner, Plain);
        ImmutableArray<AttributeValueProof> stack =
            [default, new(AttributeValueKind.RuntimeType), new(AttributeValueKind.Type, Marker), new(AttributeValueKind.Int32, Integer: 1)];

        var query = resolver.ResolveRuntimeType(ManyCall, stack);

        Assert.Equal(new(ManyCall, null, Marker, true), query);
        Assert.Equal(new(AttributeValueKind.Type, Plain), inner.Stack[1]);
        Assert.Equal(stack[2], inner.Stack[2]);
        inner.Answer = null;
        Assert.Null(resolver.ResolveRuntimeType(ManyCall, stack));
        Assert.Equal(2, inner.Calls);
        Assert.Null(resolver.ResolveRuntimeType(ManyCall, stack.SetItem(1, new(AttributeValueKind.Type, Holder))));
        Assert.Equal(2, inner.Calls);
        Assert.Throws<ArgumentNullException>(() => resolver.ResolveRuntimeType(null!, stack));
        Assert.Throws<ArgumentException>(() => resolver.ResolveRuntimeType(ManyCall, default));
        Assert.Throws<ArgumentException>(() => resolver.ResolveRuntimeType(ManyCall, [default]));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeAttributeQueryResolver(null!, Plain));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeAttributeQueryResolver(inner, null!));
    }

    [Fact]
    public void CandidatesAreTheRunTimeTypesThatCarryTheAttributeInOrderAndArePlannedOnce()
    {
        var generic = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Example", "Box`1", false), [Holder]);
        var primitive = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var planner = new Planner(type => type == Plain ? None(AttributeQueryOperation.GetMany) : Found(AttributeQueryOperation.GetMany));
        var selector = new RuntimeTypeAttributeCandidateSelector(planner);
        CliTypeIdentity[] types = [Plain, Holder, generic, primitive, CliTypeIdentity.SzArray(Holder),
            CliTypeIdentity.GenericParameter(method: false, 0), Holder];

        var selection = selector.Select(Query(AttributeQueryOperation.GetMany, null), types);

        Assert.Null(selection.Failure);
        Assert.Equal([.. new[] { Holder, generic, primitive }.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)],
            selection.Cases.Select(found => found.Type));
        Assert.Equal(4, planner.Planned.Count);
        Assert.All(planner.Planned, query => Assert.Equal(Marker, query.Filter));
        Assert.Equal(selection.Cases.Select(found => found.Type),
            selector.Select(Query(AttributeQueryOperation.GetMany, null), types).Cases.Select(found => found.Type));
        Assert.Equal(4, planner.Planned.Count);
    }

    [Theory]
    [InlineData((int)AttributeQueryOperation.IsDefined, true, false, true, true)]
    [InlineData((int)AttributeQueryOperation.IsDefined, false, true, false, true)]
    [InlineData((int)AttributeQueryOperation.IsDefined, true, true, false, false)]
    [InlineData((int)AttributeQueryOperation.GetOne, null, true, false, true)]
    [InlineData((int)AttributeQueryOperation.GetMany, null, false, true, true)]
    [InlineData((int)AttributeQueryOperation.GetMany, null, false, false, false)]
    public void ACandidateAnswersThroughTheResultsItsInheritanceCanReach(int operationValue, bool? inherit,
        bool direct, bool inherited, bool expected)
    {
        var operation = (AttributeQueryOperation)operationValue;
        var selector = new RuntimeTypeAttributeCandidateSelector(new Planner(_ =>
            new(Holder, Marker, Result(operation, direct), Result(operation, inherited))));

        var selection = selector.Select(Query(operation, inherit), [Holder]);

        Assert.Equal(expected ? 1 : 0, selection.Cases.Length);
    }

    [Fact]
    public void AnUnplannableCandidateKeepsTheRuntimeQueryAndTargetedQueriesAreRejected()
    {
        var selector = new RuntimeTypeAttributeCandidateSelector(new Planner(_ =>
            throw new CompilerException(new(DiagnosticCode.UnsupportedMetadata, "unplannable"))));

        var selection = selector.Select(Query(AttributeQueryOperation.GetMany, true), [Holder]);
        Assert.Empty(selection.Cases);
        Assert.Equal("unplannable", selection.Failure);
        Assert.Throws<ArgumentException>(() => selector.Select(Query(AttributeQueryOperation.GetMany, true) with { Target = Holder }, [Holder]));
        Assert.Throws<ArgumentException>(() => selector.Select(Query(AttributeQueryOperation.GetMany, true) with { TargetAssembly = Assembly }, [Holder]));
        Assert.Throws<ArgumentNullException>(() => selector.Select(null!, [Holder]));
        Assert.Throws<ArgumentNullException>(() => selector.Select(Query(AttributeQueryOperation.GetMany, true), null!));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeAttributeCandidateSelector(null!));
    }

    [Fact]
    public void TheDispatchComparesEachCaseAndSplicesItsFragmentOverTheReloadedArguments()
    {
        var fragments = new Fragments();
        var builder = new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder());
        var nullReference = Method(".ctor", 10, isStatic: false);
        var request = Request([new(Holder, Found(AttributeQueryOperation.GetMany)), new(Plain, Found(AttributeQueryOperation.GetMany))],
            nullReference, nullArgumentName: null);

        var fragment = builder.Build(request);

        // The three fragments' unused Plain local is one local: a query runs one case.
        Assert.Equal([TypeType, Marker, Bool, Plain], fragment.LocalTypes);
        Assert.Equal([7, 8, 8], fragments.Requests.Select(item => item.FirstLocal));
        Assert.All(fragments.Requests, item =>
        {
            Assert.Equal(AttributeQueryOperation.GetMany, item.Operation);
            Assert.Equal(3, item.ArgumentCount);
            Assert.Equal(2, item.InheritArgument);
            Assert.Null(item.InheritConstant);
            Assert.Equal(CliTypeIdentity.SzArray(Marker), item.ResultArrayType);
        });
        Assert.Equal(5, fragment.MaxStack);
        var operations = fragment.Instructions.Select(instruction => instruction.Operation).ToArray();
        Assert.Equal([CilOperation.StoreLocal, CilOperation.StoreLocal, CilOperation.StoreLocal,
            CilOperation.LoadLocal, CilOperation.BranchIfTrue, CilOperation.NewObject, CilOperation.Throw], operations[..7]);
        Assert.Equal(new CilOperand.Index(6), fragment.Instructions[0].Operand);
        Assert.Equal(new CilOperand.Index(4), fragment.Instructions[2].Operand);
        Assert.Equal(new CilOperand.MethodInstance(nullReference), fragment.Instructions[5].Operand);
        Assert.Equal(new CilOperand.BranchTarget(7), fragment.Instructions[4].Operand);
        Assert.Equal(2, fragment.Instructions.Count(instruction =>
            instruction.Operation == CilOperation.MaterializeType && instruction.Operand is CilOperand.TypeIdentity));
        Assert.Equal(CilOperation.Nop, operations[^1]);
        Assert.All(fragment.Instructions.Select((instruction, index) => (instruction, index)),
            item => Assert.Equal(item.index, item.instruction.Offset));
        Assert.All(fragment.Instructions.Where(instruction => instruction.Operand is CilOperand.BranchTarget),
            branch => Assert.InRange(((CilOperand.BranchTarget)branch.Operand).Offset, 0, fragment.Instructions.Length - 1));
        // Each spliced fragment's own branch lands on its own last instruction.
        var spliced = fragment.Instructions.Where(instruction => instruction.Operation == CilOperation.BranchIfFalse &&
            instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
            fragment.Instructions[target].Operation == CilOperation.Return).ToArray();
        Assert.Equal(3, spliced.Length);
        Assert.Equal([new(MemberLookupKind.Field, "1"), new(MemberLookupKind.Field, "2"), new(MemberLookupKind.Field, "3")], fragment.AskedMembers);
    }

    // Cases share a local of a type when each writes it before reading it: its first use a store, no branch landing
    // between that store and its last use. A local read first, crossed by a branch target, or whose address is taken
    // keeps a local of its own in every case.
    [Fact]
    public void CasesShareTheLocalsTheyWriteBeforeReading()
    {
        var fragments = new LocalFragments();
        var request = Request([new(Holder, Found(AttributeQueryOperation.GetMany)), new(Plain, Found(AttributeQueryOperation.GetMany))],
            Method(".ctor", 10, isStatic: false), nullArgumentName: null);

        var fragment = new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder()).Build(request);

        // Arguments (3), then the first case's four locals; the later cases add the three that cannot be shared.
        Assert.Equal([TypeType, Marker, Bool, Plain, Plain, Plain, Plain, Plain, Plain, Plain, Plain, Plain, Plain],
            fragment.LocalTypes);
        var stored = fragment.Instructions.Where(instruction => instruction.Operation == CilOperation.StoreLocal)
            .Select(instruction => ((CilOperand.Index)instruction.Operand).Value).ToArray();
        // The three argument stores, then each case's first store: local 7, shared by every case.
        Assert.Equal([6, 5, 4, 7, 7, 7], stored[..3].Concat(stored.Where(local => local == 7)).ToArray());
        var addressed = fragment.Instructions.Where(instruction => instruction.Operation == CilOperation.LoadLocalAddress)
            .Select(instruction => ((CilOperand.Index)instruction.Operand).Value).ToArray();
        Assert.Equal(3, addressed.Distinct().Count());
    }

    // A query is decided over its validated stack entries; a stack without them is rejected by name.
    [Fact]
    public void ADecisionWithoutTheQuerysStackEntriesIsRejected()
    {
        var fixture = new ReducerFixture();
        var acceptor = new RuntimeTypeAttributeQueryAcceptor(fixture, fixture);
        var call = new AttributeQueryCall(AttributeQueryOperation.GetMany, 2, 1, null, null);

        Assert.Equal("stack", Assert.Throws<ArgumentException>(() => acceptor.Decide(call, default, [])).ParamName);
        Assert.Equal("stack", Assert.Throws<ArgumentException>(() => acceptor.Decide(call, [default], [])).ParamName);
        // A program without System.Attribute reports no unplanned query.
        Assert.Empty(NoUnplannedAttributeQueries.Instance.Find(fixture.Program()));
    }

    [Fact]
    public void ADispatchWithoutCasesAnswersOtherwiseAndAStaticQueryNamesItsElement()
    {
        var fragments = new Fragments();
        var argumentNull = Method(".ctor", 11, isStatic: false);
        var fragment = new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder()).Build(Request([], argumentNull, "element"));

        Assert.Single(fragments.Requests);
        Assert.Contains(fragment.Instructions, instruction => instruction is
        { Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: "element" } });
        Assert.DoesNotContain(fragment.Instructions, instruction => instruction.Operation == CilOperation.MaterializeType);
        Assert.Throws<ArgumentException>(() => new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder())
            .Build(Request([], argumentNull, null) with { ArgumentTypes = [TypeType] }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder())
            .Build(Request([], argumentNull, null) with { FirstLocal = -1 }));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder()).Build(null!));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeAttributeDispatchBuilder(null!, new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeTypeAttributeDispatchBuilder(fragments, null!));
    }

    [Fact]
    public void TheReducerLowersEachQueryOnceFromTheMethodsOwnBody()
    {
        var fixture = new ReducerFixture();

        var reduced = fixture.Reduce();

        Assert.Equal([fixture.Name], reduced.Keys);
        AssertOptimizedAgain(fixture.Output, reduced[fixture.Name], Marker, Marker);
        Assert.True(fixture.RuntimeTypes!.SetEquals([Holder, Plain]));
        Assert.Equal([2, 4], fixture.Requests.Select(request => request.FirstLocal));
        Assert.Equal([ReducerFixture.Argument, null], fixture.Requests.Select(request => request.NullArgumentName));
        Assert.Equal([fixture.ArgumentNull, fixture.NullReference], fixture.Requests.Select(request => request.NullTargetException));
        Assert.Equal([TypeType], fixture.Requests[0].ArgumentTypes);
        Assert.Equal([Holder, TypeType], fixture.Requests[1].ArgumentTypes);
        Assert.All(fixture.Requests, request =>
        {
            Assert.Equal(CliTypeIdentity.SzArray(Marker), request.ResultArrayType);
            Assert.Same(fixture.Ambiguity, request.AmbiguityConstructor);
            Assert.Empty(Assert.IsType<AttributeRetrievalResult>(request.Otherwise.Direct).Attributes);
        });
        Assert.Equal([1, 3], fixture.Replacements!.Keys.Order());
    }

    [Fact]
    public void LaterRoundsLowerAgainFromTheOwnBodyOnlyWhenTheCasesChange()
    {
        var fixture = new ReducerFixture();
        fixture.Reduce();
        fixture.Current = fixture.Output;

        Assert.Empty(fixture.Reduce());
        fixture.Cases = [new(Plain, Found(AttributeQueryOperation.IsDefined))];
        var reduced = fixture.Reduce();

        AssertOptimizedAgain(fixture.Output, reduced[fixture.Name], Marker, Marker);
        Assert.All(fixture.Lowered, body => Assert.Same(fixture.Body, body));
        Assert.Equal(3, fixture.Lowered.Count);
    }

    // A later closure build of the same program (a second analysis) starts from the body as read: the reducer lowers it
    // again rather than take the earlier build's rewrite as done.
    [Fact]
    public void ALaterBuildLowersTheBodyAsReadAgain()
    {
        var fixture = new ReducerFixture();
        AssertOptimizedAgain(fixture.Output, fixture.Reduce()[fixture.Name], Marker, Marker);
        fixture.Current = fixture.Output;
        Assert.Empty(fixture.Reduce());

        fixture.Current = fixture.Body;

        AssertOptimizedAgain(fixture.Output, fixture.Reduce()[fixture.Name], Marker, Marker);
    }

    // A query on an assembly known only at run time is the run-time assembly lowering's: its cases are the assemblies it
    // answered with, and the dispatch throws ArgumentNullException or NullReferenceException on a null target as for a
    // Type.
    [Fact]
    public void TheReducerAnswersARunTimeAssemblyQueryWithItsAssemblyCases()
    {
        var found = new RuntimeAssemblyAttributeCase(Assembly, [(CilOperation.LoadNull, new CilOperand.None())],
            Found(AttributeQueryOperation.GetMany));
        var fixture = new ReducerFixture
        {
            ProofKind = AttributeValueKind.Unknown,
            AssemblyDecision = new RuntimeAssemblyAttributeQueryDecision.Answered(new(new(AttributeQueryOperation.GetMany, 1, 0,
                null, null), null, Marker, false), [found]),
        };

        var reduced = fixture.Reduce();

        AssertOptimizedAgain(fixture.Output, reduced[fixture.Name]);
        Assert.Same(fixture.Facts, fixture.DecidedWith);
        // Once for both queries.
        Assert.Equal(1, fixture.FactReads);
        Assert.Equal(2, fixture.Requests.Count);
        Assert.All(fixture.Requests, request => Assert.Equal([found], request.Cases));
        Assert.Equal([ReducerFixture.Argument, null], fixture.Requests.Select(request => request.NullArgumentName));
        Assert.Equal([fixture.ArgumentNull, fixture.NullReference], fixture.Requests.Select(request => request.NullTargetException));
        Assert.All(fixture.Requests, request => Assert.False(request.InheritConstant));
    }

    // An edited method is reduced alone, but the facts are the whole program's.
    [Fact]
    public void MethodsWithoutAQueryDoNotReadTheProgramsFacts()
    {
        var fixture = new ReducerFixture { Missing = "queries", AssemblyDecision = new RuntimeAssemblyAttributeQueryDecision.Declined("own class") };

        Assert.Empty(fixture.Reduce());

        Assert.Equal(0, fixture.FactReads);
    }

    // A compile without the run-time assembly lowering (a core library without assembly sources) leaves a query that
    // is not on a run-time Type as it is.
    [Fact]
    public void WithoutAnAssemblyAcceptorANonTypeQueryKeepsItsCall()
    {
        var fixture = new ReducerFixture { ProofKind = AttributeValueKind.Unknown };

        Assert.Empty(fixture.Reduce());
        Assert.Empty(fixture.Requests);
    }

    // A later round that declines every query an earlier round answered puts the body's calls back, which keep their
    // run-time paths; the round after it has nothing to reduce.
    [Fact]
    public void ALaterRoundThatDeclinesEveryQueryRestoresTheCalls()
    {
        var fixture = new ReducerFixture
        {
            ProofKind = AttributeValueKind.Unknown,
            AssemblyDecision = new RuntimeAssemblyAttributeQueryDecision.Answered(new(new(AttributeQueryOperation.GetMany, 1, 0,
                null, null), null, Marker, null), []),
        };
        fixture.Reduce();
        fixture.Current = fixture.Output;
        fixture.AssemblyDecision = new RuntimeAssemblyAttributeQueryDecision.Declined("own class");

        var restored = fixture.Reduce();

        Assert.Same(fixture.Body, restored[fixture.Name]);
        fixture.Current = fixture.Body;
        Assert.Empty(fixture.Reduce());
    }

    // The settled program's report reads the program's assembly facts once, for every query's fallback classifier, so a
    // declined query on a run-time assembly says why; a compile without the run-time assembly lowering reads none. (The
    // fixture's queries are none of CoreLib's query APIs, so no query is classified here.)
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheReportReadsTheProgramsAssemblyFactsOnce(bool withFacts)
    {
        var fixture = new ReducerFixture();
        var finder = new UnplannedAttributeQueryFinder(fixture, fixture, fixture, null!, null!, withFacts ? fixture : null);

        Assert.Empty(finder.Find(fixture.Program()));

        Assert.Equal(withFacts ? 1 : 0, fixture.FactReads);
    }

    // The reducer's rewrite, folded, and marked for the optimizer: an answer of no attributes is an empty array that only
    // inlining its enumerator lets a foreach over it go.
    // It names the attribute of each query that became a switch over types.
    private static void AssertOptimizedAgain(CilMethodBody folded, CilMethodBody reduced, params CliTypeIdentity[] asked)
    {
        Assert.Equal(asked, reduced.AskedAttributes);
        Assert.Equal(folded.Instructions, reduced.Instructions);
        Assert.False(folded.OptimizesAgain);
        Assert.True(reduced.OptimizesAgain);
    }

    [Theory]
    [InlineData("queries")]
    [InlineData("proofs")]
    [InlineData("resolve")]
    [InlineData("select")]
    public void BodiesWithoutAnswerableQueriesAreLeftAsTheyAre(string missing)
    {
        var fixture = new ReducerFixture { Missing = missing };

        Assert.Empty(fixture.Reduce());
        Assert.Equal(missing == "queries" ? 0 : 1, fixture.Lowered.Count);
        Assert.Throws<ArgumentNullException>(() => fixture.Create().Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => fixture.Create().Reduce(fixture.Program(), null!));
    }

    [Fact]
    public void AProgramWithoutAttributesHasNothingToReduce()
    {
        var program = new ReducerFixture().Program();
        var reducer = EmptyProgramReducer.Instance;

        Assert.Empty(reducer.Reduce(program, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(program, null!));
    }

    private static ResolvedAttributeQuery Query(AttributeQueryOperation operation, bool? inherit) =>
        new(new(operation, 2, 1, null, inherit is null ? 0 : null), null, Marker, inherit);

    private static AttributeQueryResult Result(AttributeQueryOperation operation, bool found) =>
        operation == AttributeQueryOperation.IsDefined
            ? new AttributeExistenceResult(found)
            : new AttributeRetrievalResult(found ? [new AttributeConstructionPlan(Marker, Method(".ctor", 5, isStatic: false), [], [])] : []);

    private static AttributeQueryEntry Found(AttributeQueryOperation operation) =>
        new(Holder, Marker, Result(operation, true), Result(operation, true));

    private static AttributeQueryEntry None(AttributeQueryOperation operation) =>
        new(Plain, Marker, Result(operation, false), Result(operation, false));

    private static RuntimeTypeAttributeDispatchRequest Request(ImmutableArray<RuntimeTypeAttributeCase> cases,
        MethodInstanceModel nullTarget, string? nullArgumentName) =>
        new(ManyCall, [TypeType, Marker, Bool], ImmutableArray<RuntimeAttributeCase>.CastUp(cases),
            None(AttributeQueryOperation.GetMany), null,
            CliTypeIdentity.SzArray(Marker), null, nullTarget, nullArgumentName, 4);

    private static MethodInstanceModel Method(string name, int token, bool isStatic, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), [.. parameters]);
        return new(new(new(Assembly, token), new(Assembly, 0x02000001), name, isStatic, signature, 0), Holder, [], signature);
    }

    private sealed class Relationships(params CliTypeIdentity[] compatible) : ITypeRelationshipClassifier
    {
        public List<CliTypeIdentity> Asked { get; } = [];

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Asked.Add(candidate);
            return new(compatible.Contains(candidate) ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
        }
    }

    private sealed class StaticResolver : IAttributeQueryResolver
    {
        public ResolvedAttributeQuery? Answer { get; set; }
        public ImmutableArray<AttributeValueProof> Stack { get; private set; }
        public int Calls { get; private set; }

        public ResolvedAttributeQuery? Resolve(AttributeQueryCall call, ImmutableArray<AttributeValueProof> stack)
        {
            Calls++;
            Stack = stack;
            return Answer;
        }
    }

    private sealed class Planner(Func<CliTypeIdentity, AttributeQueryEntry> plan) : IAttributeQueryPlanner
    {
        public List<ResolvedAttributeQuery> Planned { get; } = [];

        public AttributeQueryEntry Plan(ResolvedAttributeQuery query)
        {
            Planned.Add(query);
            return plan(query.Target!);
        }
    }

    // A fragment that pops the arguments and ends in a branch to its own last instruction.
    private sealed class Fragments : IAttributeQueryCilBuilder
    {
        public List<AttributeQueryCilRequest> Requests { get; } = [];

        public AttributeCilFragment Build(AttributeQueryCilRequest request)
        {
            Requests.Add(request);
            return new([
                new(0, 1, CilOperation.Pop, new CilOperand.None()),
                new(1, 2, CilOperation.Pop, new CilOperand.None()),
                new(2, 3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
                new(3, 4, CilOperation.LoadNull, new CilOperand.None()),
                new(4, 5, CilOperation.Return, new CilOperand.None())], [Plain], 5)
            { AskedMembers = [new(MemberLookupKind.Field, $"{Requests.Count}")] };
        }
    }

    // Four locals: 0 stored then read (shareable), 1 read before it is written, 2 stored then read across a branch
    // target, 3 address-taken. The fragment starts at request.FirstLocal.
    private sealed class LocalFragments : IAttributeQueryCilBuilder
    {
        public AttributeCilFragment Build(AttributeQueryCilRequest request)
        {
            var first = request.FirstLocal;
            CilInstruction I(int offset, CilOperation operation, CilOperand operand) => new(offset, offset + 1, operation, operand);
            return new([
                I(0, CilOperation.Pop, new CilOperand.None()),
                I(1, CilOperation.Pop, new CilOperand.None()),
                I(2, CilOperation.Pop, new CilOperand.None()),
                I(3, CilOperation.LoadNull, new CilOperand.None()),
                I(4, CilOperation.StoreLocal, new CilOperand.Index(first)),
                I(5, CilOperation.LoadLocal, new CilOperand.Index(first)),
                I(6, CilOperation.Pop, new CilOperand.None()),
                I(7, CilOperation.LoadLocal, new CilOperand.Index(first + 1)),
                I(8, CilOperation.StoreLocal, new CilOperand.Index(first + 1)),
                I(9, CilOperation.LoadNull, new CilOperand.None()),
                I(10, CilOperation.StoreLocal, new CilOperand.Index(first + 2)),
                I(11, CilOperation.LoadLocal, new CilOperand.Index(first + 1)),
                I(12, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(13)),
                I(13, CilOperation.LoadLocal, new CilOperand.Index(first + 2)),
                I(14, CilOperation.Pop, new CilOperand.None()),
                I(15, CilOperation.LoadLocalAddress, new CilOperand.Index(first + 3)),
                I(16, CilOperation.Pop, new CilOperand.None()),
                I(17, CilOperation.Return, new CilOperand.None())], [Plain, Plain, Plain, Plain], 2);
        }
    }

    private sealed class ReducerFixture : ICalledMethodResolver, IAttributeQueryClassifier, IControlFlowGraphBuilder,
        ITypedStackValidator, IAttributeProvenanceAnalyzer, IRuntimeTypeAttributeQueryResolver,
        IRuntimeTypeAttributeCandidateSelector, IRuntimeTypeAttributeDispatchBuilder, IAttributeQueryBodyRewriter,
        IAttributeQueryCompileTimeAnswerer, IRuntimeAssemblyAttributeQueryAcceptor, IRuntimeAssemblyFactsReader
    {
        private readonly MethodInstanceModel _caller = Method("Caller", 1, isStatic: true);
        private readonly MethodInstanceModel _staticQuery = Method("GetCustomAttributes", 2, isStatic: true, TypeType);
        private readonly MethodInstanceModel _instanceQuery = Method("GetCustomAttributes", 3, isStatic: false, TypeType);
        private readonly MethodInstanceModel _ordinary = Method("Ordinary", 4, isStatic: true);
        private readonly AttributeQueryCall _call = new(AttributeQueryOperation.GetMany, 1, 0, null, null);

        internal ReducerFixture()
        {
            Body = new(_caller.Definition, 2, [CliValueKind.I4, CliValueKind.I4],
                [new(0, 1, CilOperation.Nop, new CilOperand.None()),
                 new(1, 2, CilOperation.Call, new CilOperand.None()),
                 new(2, 3, CilOperation.Call, new CilOperand.None()),
                 new(3, 4, CilOperation.CallVirtual, new CilOperand.None()),
                 new(4, 5, CilOperation.Return, new CilOperand.None())])
            { MethodInstance = _caller };
            // The rewrite replaces the two queries; the ordinary call stays.
            Output = Body with
            {
                MaxStack = 6,
                Instructions = [.. Body.Instructions.Select(instruction => instruction.Offset is 1 or 3
                    ? instruction with { Operation = CilOperation.Nop }
                    : instruction)],
            };
            Current = Body;
        }

        internal CilMethodBody Body { get; }
        internal CilMethodBody Output { get; }
        internal CilMethodBody Current { get; set; }
        internal string Name => _caller.CanonicalName;
        internal const string Argument = "element";
        internal string? Missing { get; init; }
        // The queries' target proof: a run-time Type, or (Unknown) an assembly the run-time assembly lowering decides,
        // which is composed only where AssemblyDecision is set.
        internal AttributeValueKind ProofKind { get; init; } = AttributeValueKind.RuntimeType;
        internal RuntimeAssemblyAttributeQueryDecision? AssemblyDecision { get; set; }
        internal RuntimeAssemblyFacts Facts { get; } = RuntimeAssemblyFacts.None with { HoldsAssemblies = true };
        internal RuntimeAssemblyFacts? DecidedWith { get; private set; }
        internal int FactReads { get; private set; }
        internal MethodInstanceModel Ambiguity { get; } = Method(".ctor", 20, isStatic: false);
        internal MethodInstanceModel NullReference { get; } = Method(".ctor", 21, isStatic: false);
        internal MethodInstanceModel ArgumentNull { get; } = Method(".ctor", 22, isStatic: false);
        internal ImmutableArray<RuntimeTypeAttributeCase> Cases { get; set; } = [new(Holder, Found(AttributeQueryOperation.GetMany))];
        internal ImmutableHashSet<CliTypeIdentity>? RuntimeTypes { get; private set; }
        internal List<CilMethodBody> Lowered { get; } = [];
        internal List<RuntimeTypeAttributeDispatchRequest> Requests { get; } = [];
        internal ImmutableDictionary<int, AttributeCilFragment>? Replacements { get; private set; }
        private RuntimeTypeAttributeQueryReducer? _reducer;

        internal RuntimeTypeAttributeQueryReducer Create() => _reducer ??= new(this, this, this, this, this,
            new RuntimeTypeAttributeQueryAcceptor(this, this), this, this,
            this, Ambiguity, NullReference, ArgumentNull, new PassThrough(),
            AssemblyDecision is null ? null : this, AssemblyDecision is null ? null : this);

        public RuntimeAssemblyFacts Read(ReachableProgram program)
        {
            FactReads++;
            return Facts;
        }

        public RuntimeAssemblyAttributeQueryDecision Decide(MethodInstanceModel method, AttributeQueryCall call,
            ImmutableArray<AttributeValueProof> stack, RuntimeAssemblyFacts assemblies)
        {
            DecidedWith = assemblies;
            return AssemblyDecision!;
        }

        // These tests read the lowering itself; the folding after it is the specializer's own.
        private sealed class PassThrough : IMethodRewriteRule
        {
            public CilMethodBody Rewrite(CilMethodBody body) => body;
        }

        // The fixture's queries take run-time Types, which the compile-time answer never sees.
        public AttributeQueryAnswer Answer(AttributeQueryCall call, ImmutableArray<AttributeValueProof> stack, int firstLocal) =>
            new AttributeQueryAnswer.Unresolved();

        internal ImmutableDictionary<string, CilMethodBody> Reduce() =>
            ((NetWasm.Compiler.Analysis.Constants.IReachableProgramReducer)Create()).Reduce(Program(), ReachabilityRoots.Empty);

        internal ReachableProgram Program()
        {
            var graph = new ControlFlowGraphBuilderFactory().Create().Build(Current);
            var body = new ManagedMethodBody(_caller, new(graph,
                ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
                ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
            return new ReachableProgram(null, ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(_caller.Definition.Key, body).ToProgramDictionary(),
                [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
                ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, [])
            {
                ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add(Name, body).ToProgramDictionary(),
                RuntimeTypes = [Holder],
                AllocatedTypes = [Plain, Holder],
            };
        }

        public MethodInstanceModel? Resolve(CilInstruction instruction) => instruction.Offset switch
        {
            1 => _staticQuery,
            2 => _ordinary,
            3 => _instanceQuery,
            _ => null,
        };

        public AttributeQueryCall? Classify(MethodInstanceModel method) =>
            Missing == "queries" || method == _ordinary ? null : _call;

        public ControlFlowGraph Build(CilMethodBody body)
        {
            Lowered.Add(body);
            return new ControlFlowGraphBuilderFactory().Create().Build(body);
        }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

        public ImmutableDictionary<int, ImmutableArray<AttributeValueProof>> Analyze(ValidatedControlFlowGraph controlFlow)
        {
            ImmutableArray<AttributeValueProof> proof = [new(ProofKind)];
            return Missing == "proofs"
                ? ImmutableDictionary<int, ImmutableArray<AttributeValueProof>>.Empty
                : ImmutableDictionary<int, ImmutableArray<AttributeValueProof>>.Empty.Add(1, proof).Add(3, proof);
        }

        public ResolvedAttributeQuery? ResolveRuntimeType(AttributeQueryCall call, ImmutableArray<AttributeValueProof> stack) =>
            Missing == "resolve" ? null : new(call, null, Marker, true);

        public RuntimeTypeAttributeSelection Select(ResolvedAttributeQuery query, IEnumerable<CliTypeIdentity> runtimeTypes)
        {
            RuntimeTypes = [.. runtimeTypes];
            return Missing == "select" ? RuntimeTypeAttributeSelection.Unplannable("unplannable") : new(Cases, null);
        }

        public AttributeCilFragment Build(RuntimeTypeAttributeDispatchRequest request)
        {
            Requests.Add(request);
            return new([new(0, 1, CilOperation.Nop, new CilOperand.None())], [Plain, Plain], 4);
        }

        public CilMethodBody Rewrite(CilMethodBody body, ImmutableDictionary<int, AttributeCilFragment> replacements)
        {
            Assert.Same(Body, body);
            Replacements = replacements;
            return Output;
        }
    }
}
