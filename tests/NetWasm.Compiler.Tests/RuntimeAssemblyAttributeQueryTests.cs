// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

// The collaborators that answer an attribute query on an assembly known only at run time: the facts a reached program
// gives about the Assembly objects it can hold, and the acceptor that turns them, with one sealed filter, into a switch
// over the assemblies that carry the attribute.
public sealed class RuntimeAssemblyAttributeQueryTests
{
    private static readonly AssemblyIdentity CoreLib = new("CoreLib");
    private static readonly AssemblyIdentity Alpha = new("Alpha");
    private static readonly AssemblyIdentity Bare = new("Bare");
    private static readonly AssemblyIdentity Entry = new("Entry");
    private static readonly AssemblyIdentity Listed = new("Listed");
    private static readonly AssemblyIdentity Other = new("Other");
    private static readonly CliTypeIdentity AssemblyType = CliTypeIdentity.Named(CoreLib, "System.Reflection", "Assembly", false);
    private static readonly CliTypeIdentity RuntimeAssemblyType =
        CliTypeIdentity.Named(CoreLib, "System.Reflection", "RuntimeAssembly", false);
    private static readonly CliTypeIdentity MemberInfo = CliTypeIdentity.Named(CoreLib, "System.Reflection", "MemberInfo", false);
    private static readonly CliTypeIdentity Marker = CliTypeIdentity.Named(Alpha, "Example", "MarkerAttribute", false);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Alpha, "Example", "Holder", false);
    private static readonly CliTypeIdentity First = CliTypeIdentity.Named(Bare, "Example", "AAA", false);
    private static readonly CliTypeIdentity Last = CliTypeIdentity.Named(Bare, "Example", "ZZZ", false);
    private static readonly CliTypeIdentity Own = CliTypeIdentity.Named(Alpha, "Example", "OwnAssembly", false);
    private static readonly EntityKey EntryReader = new(CoreLib, 0x06000010);

    [Fact]
    public void TheFactsNameEachAssemblysComparandTheEntryTheListAndAnAssemblyClassOfTheProgramsOwn()
    {
        var reader = Reader();
        var program = Program(entryPoint: true, reachesEntry: true) with
        {
            RequiresAssemblies = true,
            RequiresAssemblyEnumeration = true,
            // An array sorts before its assembly's named type by name, but the named type is the comparand; a generic
            // parameter has its owner's assembly, which the facts leave to the owner.
            RuntimeTypes = [Holder, CliTypeIdentity.SzArray(First), Last, CliTypeIdentity.GenericParameter(method: false, 0)],
            // RuntimeAssembly is CoreLib's own; an array of the program's class is no class.
            AllocatedTypes = [Holder, RuntimeAssemblyType, CliTypeIdentity.SzArray(Own), Own],
        };

        var facts = reader.Read(program);

        Assert.True(facts.HoldsAssemblies);
        Assert.Equal(new Dictionary<AssemblyIdentity, CliTypeIdentity> { [Alpha] = Holder, [Bare] = Last, [CoreLib] = RuntimeAssemblyType },
            facts.TypeOf);
        Assert.Equal(Entry, facts.Entry);
        Assert.Equal([CoreLib, Listed, Other], facts.Listed.Order(Comparer<AssemblyIdentity>.Create(
            (left, right) => string.CompareOrdinal(left.Name, right.Name))));
        Assert.Equal(Own, facts.OwnAssemblyClass);
        Assert.Equal([Alpha, Bare, CoreLib, Entry, Listed, Other], facts.Assemblies);
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyFactsReader(null!, new Relationships(), AssemblyType,
            RuntimeAssemblyType, EntryReader));
    }

    // Without a reader of assembly indexes the program holds no Assembly of CoreLib's; without the entry reader or an
    // entry point there is no entry assembly; without the list, nothing is listed.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProgramThatReachesNoAssemblyReaderHoldsNoAssembly(bool entryPoint)
    {
        var facts = Reader().Read(Program(entryPoint, reachesEntry: !entryPoint) with { RuntimeTypes = [Holder] });

        Assert.False(facts.HoldsAssemblies);
        Assert.Equal(Holder, facts.TypeOf[Alpha]);
        Assert.Null(facts.Entry);
        Assert.Empty(facts.Listed);
        Assert.Null(facts.OwnAssemblyClass);
        Assert.Empty(facts.Assemblies);
        Assert.Empty(RuntimeAssemblyFacts.None.Assemblies);
        // Once it holds assemblies, they are those of its run-time types alone.
        Assert.Equal([Alpha], (facts with { HoldsAssemblies = true }).Assemblies);
    }

    // The switch has one case per assembly that carries the attribute, in name order, each comparing the target with
    // that assembly's Assembly as the program reaches it; an assembly without it answers as Otherwise does. Each
    // assembly is planned once per filter and operation, with no inheritance constant.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachAssemblyThatCarriesTheAttributeIsACaseWithItsComparand(bool existence)
    {
        var operation = existence ? AttributeQueryOperation.IsDefined : AttributeQueryOperation.GetMany;
        var fixture = new AcceptorFixture(operation);
        var call = new AttributeQueryCall(operation, 1, null, Marker, null) { Api = AttributeQueryApiKind.Extension };

        var decision = fixture.Decide(Method(isStatic: true, AssemblyType), call, [new(AttributeValueKind.Unknown)]);

        var answered = Assert.IsType<RuntimeAssemblyAttributeQueryDecision.Answered>(decision);
        Assert.Null(answered.Query.TargetAssembly);
        Assert.Equal(Marker, answered.Query.Filter);
        Assert.Equal([Alpha, Entry, Listed], answered.Cases.Select(found => found.Assembly));
        Assert.Equal([
            (CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Holder)),
            (CilOperation.MaterializeType, new CilOperand.TypeIdentity(Holder)),
            (CilOperation.CallVirtual, new CilOperand.MethodInstance(fixture.TypeAssembly))], answered.Cases[0].Comparand);
        Assert.Equal([(CilOperation.Call, new CilOperand.MethodInstance(fixture.EntryAssembly))], answered.Cases[1].Comparand);
        Assert.Equal([
            (CilOperation.LoadString, new CilOperand.UserString("Listed")),
            (CilOperation.Call, new CilOperand.MethodInstance(fixture.FindAssembly))], answered.Cases[2].Comparand);
        Assert.Equal(new(AttributeValueKind.Assembly, Assembly: CoreLib), fixture.Resolved[0]);
        Assert.Equal([Alpha, Bare, Entry, Listed], fixture.Planned.Select(query => query.TargetAssembly!.Value));
        Assert.All(fixture.Planned, query => Assert.Null(query.InheritConstant));

        fixture.Decide(Method(isStatic: true, AssemblyType), call, [new(AttributeValueKind.Unknown)]);
        Assert.Equal(4, fixture.Planned.Count);
    }

    // A target's own query dispatches on a receiver typed Assembly.
    [Fact]
    public void AnAssemblysOwnQueryIsAnswered()
    {
        var fixture = new AcceptorFixture(AttributeQueryOperation.GetMany);
        var call = new AttributeQueryCall(AttributeQueryOperation.GetMany, 3, 1, null, 2);

        var decision = fixture.Decide(Method(isStatic: false, MemberInfo) with { DeclaringType = AssemblyType }, call,
            [new(AttributeValueKind.Unknown), new(AttributeValueKind.Type, Marker), new(AttributeValueKind.Int32, Integer: 0)]);

        Assert.Equal(3, Assert.IsType<RuntimeAssemblyAttributeQueryDecision.Answered>(decision).Cases.Length);
    }

    // The lowering takes only a target the analysis cannot name whose static type is Assembly, and only one sealed
    // filter; it declines where the program creates an Assembly class of its own, or an attribute cannot be built.
    [Fact]
    public void OtherTargetsFiltersAndProgramsAreNotAnswered()
    {
        var fixture = new AcceptorFixture(AttributeQueryOperation.GetMany);
        var call = new AttributeQueryCall(AttributeQueryOperation.GetMany, 1, null, Marker, null) { Api = AttributeQueryApiKind.Extension };
        var method = Method(isStatic: true, AssemblyType);
        ImmutableArray<AttributeValueProof> unknown = [new(AttributeValueKind.Unknown)];

        Assert.IsType<RuntimeAssemblyAttributeQueryDecision.NotRunTimeAssembly>(
            fixture.Decide(method, call, [new(AttributeValueKind.Assembly, Assembly: Alpha)]));
        Assert.IsType<RuntimeAssemblyAttributeQueryDecision.NotRunTimeAssembly>(
            fixture.Decide(Method(isStatic: true, MemberInfo), call, unknown));
        fixture.Broad = true;
        Assert.IsType<RuntimeAssemblyAttributeQueryDecision.Unresolved>(fixture.Decide(method, call, unknown));
        fixture.Broad = null;
        Assert.IsType<RuntimeAssemblyAttributeQueryDecision.Unresolved>(fixture.Decide(method, call, unknown));
        fixture.Broad = false;
        Assert.Equal("the program creates an Assembly class of its own, which answers the query itself",
            Assert.IsType<RuntimeAssemblyAttributeQueryDecision.Declined>(
                fixture.Decide(method, call, unknown, fixture.Facts with { OwnAssemblyClass = Own })).Reason);
        Assert.Empty(fixture.Planned);
        fixture.Unbuildable = Bare;
        Assert.Equal("an attribute it selects on assembly Bare cannot be built: no constructor",
            Assert.IsType<RuntimeAssemblyAttributeQueryDecision.Declined>(fixture.Decide(method, call, unknown)).Reason);
    }

    [Fact]
    public void ArgumentsAreChecked()
    {
        var fixture = new AcceptorFixture(AttributeQueryOperation.GetMany);
        var acceptor = fixture.Acceptor;
        var call = new AttributeQueryCall(AttributeQueryOperation.GetMany, 1, null, Marker, null) { Api = AttributeQueryApiKind.Extension };
        var method = Method(isStatic: true, AssemblyType);
        var facts = fixture.Facts;

        Assert.Throws<ArgumentNullException>(() => acceptor.Decide(null!, call, [default], facts));
        Assert.Throws<ArgumentNullException>(() => acceptor.Decide(method, null!, [default], facts));
        Assert.Throws<ArgumentNullException>(() => acceptor.Decide(method, call, [default], null!));
        Assert.Equal("stack", Assert.Throws<ArgumentException>(() => acceptor.Decide(method, call, default, facts)).ParamName);
        Assert.Equal("stack", Assert.Throws<ArgumentException>(() => acceptor.Decide(method, call, [], facts)).ParamName);
        var type = fixture.TypeAssembly;
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyAttributeQueryAcceptor(null!, fixture, AssemblyType, type, type, type));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyAttributeQueryAcceptor(fixture, null!, AssemblyType, type, type, type));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyAttributeQueryAcceptor(fixture, fixture, null!, type, type, type));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyAttributeQueryAcceptor(fixture, fixture, AssemblyType, null!, type, type));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyAttributeQueryAcceptor(fixture, fixture, AssemblyType, type, null!, type));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAssemblyAttributeQueryAcceptor(fixture, fixture, AssemblyType, type, type, null!));
    }

    private static RuntimeAssemblyFactsReader Reader() =>
        new(new Assemblies(), new Relationships(), AssemblyType, RuntimeAssemblyType, EntryReader);

    // A program whose entry point is declared in Entry, which reaches a method of Listed and a type of Other, and the
    // entry reader where asked.
    private static ReachableProgram Program(bool entryPoint, bool reachesEntry)
    {
        var methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty
            .Add(new(Listed, 0x06000001), Body(Method(isStatic: true)));
        if (reachesEntry)
        {
            methods = methods.Add(EntryReader, Body(Method(isStatic: true)));
        }
        var main = new MethodDefinitionModel(new(Entry, 0x06000001), new(Entry, 0x02000001), "Main", true,
            new(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 0);
        return new(entryPoint ? main : null, methods.ToProgramDictionary(), [new(Other, 0x02000002)], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
    }

    private static ManagedMethodBody Body(MethodInstanceModel method)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(new CilMethodBody(method.Definition, 1, [],
            [new(0, 1, CilOperation.Return, new CilOperand.None())])
        { MethodInstance = method });
        return new(method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    private static MethodInstanceModel Method(bool isStatic, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), [.. parameters]);
        return new(new(new(CoreLib, 0x06000002), new(CoreLib, 0x02000001), "GetCustomAttributes", isStatic, signature, 0),
            MemberInfo, [], signature);
    }

    // A type's assembly as the type table records it: an array's is its element's.
    private sealed class Assemblies : IRuntimeTypeAssemblyResolver
    {
        public AssemblyIdentity Resolve(CliTypeIdentity type) => type.Shape == CliTypeShape.SzArray
            ? Resolve(type.ElementType!)
            : type.Assembly!.Value;
    }

    // The program's own class and CoreLib's RuntimeAssembly derive from Assembly.
    private sealed class Relationships : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(target == AssemblyType && (candidate == Own || candidate == RuntimeAssemblyType)
                ? TypeRelationshipCharacteristics.Hierarchy
                : TypeRelationshipCharacteristics.None);
    }

    // Alpha has a run-time type, Bare carries no attribute, Entry is the entry assembly and Listed is listed.
    private sealed class AcceptorFixture(AttributeQueryOperation operation) : IAttributeQueryResolver, IAttributeQueryPlanner
    {
        internal MethodInstanceModel TypeAssembly { get; } = Method(isStatic: false) with { };
        internal MethodInstanceModel EntryAssembly { get; } = Method(isStatic: true);
        internal MethodInstanceModel FindAssembly { get; } = Method(isStatic: true, AssemblyType);
        internal RuntimeAssemblyFacts Facts { get; } = new(true,
            ImmutableDictionary<AssemblyIdentity, CliTypeIdentity>.Empty.Add(Alpha, Holder), Entry, [Bare, Listed], null);
        internal List<AttributeValueProof> Resolved { get; } = [];
        internal List<ResolvedAttributeQuery> Planned { get; } = [];
        // Broad: false resolves one sealed filter, true a broad one, null no query.
        internal bool? Broad { get; set; } = false;
        internal AssemblyIdentity? Unbuildable { get; set; }
        private RuntimeAssemblyAttributeQueryAcceptor? _acceptor;

        internal RuntimeAssemblyAttributeQueryAcceptor Acceptor =>
            _acceptor ??= new(this, this, AssemblyType, TypeAssembly, EntryAssembly, FindAssembly);

        internal RuntimeAssemblyAttributeQueryDecision Decide(MethodInstanceModel method, AttributeQueryCall call,
            ImmutableArray<AttributeValueProof> stack, RuntimeAssemblyFacts? facts = null) =>
            Acceptor.Decide(method, call, stack, facts ?? Facts);

        public ResolvedAttributeQuery? Resolve(AttributeQueryCall call, ImmutableArray<AttributeValueProof> stack)
        {
            Resolved.Add(stack[^call.ArgumentCount]);
            return Broad is { } broad
                ? new(call, null, Marker, true) { TargetAssembly = stack[^call.ArgumentCount].Assembly, Broad = broad }
                : null;
        }

        public AttributeQueryEntry Plan(ResolvedAttributeQuery query)
        {
            if (query.TargetAssembly == Unbuildable)
            {
                throw new CompilerException(new(DiagnosticCode.UnsupportedMetadata, "no constructor"));
            }
            Planned.Add(query);
            var found = query.TargetAssembly != Bare;
            AttributeQueryResult result = operation == AttributeQueryOperation.IsDefined
                ? new AttributeExistenceResult(found)
                : new AttributeRetrievalResult(found ? [new AttributeConstructionPlan(Marker, EntryAssembly, [], [])] : []);
            return new(null, Marker, result, result) { TargetAssembly = query.TargetAssembly };
        }
    }
}
