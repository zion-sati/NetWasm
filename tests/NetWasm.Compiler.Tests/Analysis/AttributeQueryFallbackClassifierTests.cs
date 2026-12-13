// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Tests.Analysis;

// Why a reached attribute query the compile did not answer keeps its run-time path: none where nothing reaches it; a
// resolved query whose attribute cannot be built, or one the lowering kept anyway; a run-time Type target by what the
// run-time Type lowering decided; a filter the compile does not know, one that is no attribute type, one that takes
// every attribute; an assembly known only at run time by why the program's assemblies did not answer it. A query that
// dispatches on its receiver names a class of the program's that answers it itself.
public sealed class AttributeQueryFallbackClassifierTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Attribute = CliTypeIdentity.Named(CoreLib, "System", "Attribute", false);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity MemberInfo = CliTypeIdentity.Named(CoreLib, "System.Reflection", "MemberInfo", false);
    private static readonly CliTypeIdentity ParameterInfo = CliTypeIdentity.Named(CoreLib, "System.Reflection", "ParameterInfo", false);
    private static readonly CliTypeIdentity Marker = CliTypeIdentity.Named(Program, "Fixtures", "MarkerAttribute", false);
    private static readonly CliTypeIdentity Plain = CliTypeIdentity.Named(Program, "Fixtures", "Plain", false);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Program, "Fixtures", "Holder", false);
    private static readonly CliTypeIdentity Open = CliTypeIdentity.Named(Program, "Fixtures", "Tagged`1", false);
    private static readonly CliTypeIdentity Answering = CliTypeIdentity.Named(Program, "Fixtures", "OwnMember", false);
    private static readonly CliTypeIdentity RuntimeMember = CliTypeIdentity.Named(CoreLib, "System.Reflection", "RuntimeMethodInfo", false);
    private static readonly CliTypeIdentity AssemblyType = CliTypeIdentity.Named(CoreLib, "System.Reflection", "Assembly", false);
    private static readonly CliTypeIdentity ModuleType = CliTypeIdentity.Named(CoreLib, "System.Reflection", "Module", false);
    private static readonly AttributeQueryCall Query = new(AttributeQueryOperation.GetMany, 2, 1, null, null);
    private static readonly AttributeValueProof TypeTarget = new(AttributeValueKind.Type, Holder);
    private static readonly AttributeValueProof RuntimeTarget = new(AttributeValueKind.RuntimeType);

    [Fact]
    public void ACallNothingReachesKeepsNoReport() =>
        Assert.Null(Classify(new(Call(), Method(MemberInfo), Query, null)));

    [Fact]
    public void AResolvedQueryReportsWhetherItsAttributeCanBeBuilt()
    {
        var resolved = new ResolvedAttributeQuery(Query, Holder, Marker, null);
        var unbuildable = Classify(Reference(TypeTarget, Filter(Marker)), resolve: (_, _) => resolved,
            plan: _ => throw new CompilerException(new(DiagnosticCode.UnsupportedMetadata, "no constructor")));
        var kept = Classify(Reference(TypeTarget, Filter(Marker)), resolve: (_, _) => resolved, plan: _ => null!);

        Assert.Equal((AttributeQueryFallbackKind.UnbuildableAttribute, "no constructor"), (unbuildable!.Kind, unbuildable.Detail));
        Assert.Equal(AttributeQueryFallbackKind.Unresolved, kept!.Kind);
    }

    [Fact]
    public void ARunTimeTypeTargetReportsWhatItsLoweringDecided()
    {
        var reference = Reference(RuntimeTarget, Filter(Marker));

        Assert.Equal(AttributeQueryFallbackKind.UnbuildableRunTimeAttribute,
            Classify(reference, decide: new RuntimeTypeAttributeQueryDecision.Unbuildable("bad"))!.Kind);
        Assert.Equal(AttributeQueryFallbackKind.EveryAttribute,
            Classify(Reference(RuntimeTarget, Filter(Object)), decide: new RuntimeTypeAttributeQueryDecision.Unresolved())!.Kind);
        Assert.Equal(AttributeQueryFallbackKind.Unresolved,
            Classify(reference, decide: new RuntimeTypeAttributeQueryDecision.Unresolved())!.Kind);
        Assert.Equal(AttributeQueryFallbackKind.RunTimeFilter,
            Classify(Reference(RuntimeTarget, new(AttributeValueKind.Unknown)), decide: new RuntimeTypeAttributeQueryDecision.Unresolved())!.Kind);
    }

    [Fact]
    public void AFilterThatIsNoAttributeTypeOrTakesEveryAttributeIsNamed()
    {
        Assert.Equal(AttributeQueryFallbackKind.NotAnAttributeFilter, Classify(Reference(TypeTarget, Filter(Plain)))!.Kind);
        Assert.Equal(AttributeQueryFallbackKind.Unresolved, Classify(Reference(TypeTarget, Filter(Object)))!.Kind);
        Assert.Equal(AttributeQueryFallbackKind.Unresolved, Classify(Reference(TypeTarget, Filter(Attribute)))!.Kind);
        Assert.Equal(AttributeQueryFallbackKind.Unresolved, Classify(Reference(TypeTarget, Filter(Open)))!.Kind);
        // Attribute's statics check a Type target's filter first, so one that is no attribute type throws there.
        Assert.Null(Classify(Reference(TypeTarget, Filter(Plain)) with { Call = Query with { Api = AttributeQueryApiKind.AttributeStatic } }));
        Assert.Null(Classify(Reference(new(AttributeValueKind.Module, Assembly: Program), Filter(Plain)) with
        {
            Call = Query with { Api = AttributeQueryApiKind.AttributeStatic },
        }));
        // Attribute's Assembly and Module statics check the filter before they ask the target, whatever it is.
        foreach (var scope in new[] { AssemblyType, ModuleType })
        {
            Assert.Null(Classify(new(Call(), Method(Attribute, scope), Query with { Api = AttributeQueryApiKind.AttributeStatic },
                [new(AttributeValueKind.Unknown), Filter(Plain)])));
        }
    }

    // A target's own query on a receiver the compile cannot name answers itself where the receiver is the program's own:
    // its class is named, before a ParameterInfo; without ParameterInfo in the program, a program class alone. Arrays and
    // open instantiations among the run-time types answer nothing, and nor does the runtime's own reflection class.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReceiverOfTheProgramsOwnClassAnswersItself(bool parameterInfo)
    {
        var openInstance = CliTypeIdentity.GenericInstantiation(Open, [CliTypeIdentity.GenericParameter(method: false, 0)]);
        var closedInstance = CliTypeIdentity.GenericInstantiation(Open, [Object]);
        var fallback = Classify(new(Call(), Method(MemberInfo), Query, [new(AttributeValueKind.Unknown), Filter(Marker)]),
            runtimeTypes: [CliTypeIdentity.SzArray(Answering), openInstance, closedInstance, RuntimeMember, Answering, ParameterInfo, Open],
            parameterInfo: parameterInfo);

        Assert.Equal(Answering, fallback!.AnsweringType);
    }

    // A query on an assembly known only at run time says why the program's assemblies declined it where the run-time
    // assembly lowering did; it keeps the general reason where that lowering left the query unresolved, answered it, or
    // was not asked (no lowering, or no facts of the program).
    [Fact]
    public void ARunTimeAssemblyTargetReportsWhyTheProgramsAssembliesDeclinedIt()
    {
        var reference = new AttributeQueryReference(Call(), Method(AssemblyType), Query,
            [new(AttributeValueKind.Unknown), Filter(Marker)]);
        var facts = RuntimeAssemblyFacts.None;
        var declined = new AssemblyAcceptor(new RuntimeAssemblyAttributeQueryDecision.Declined("a reason"));

        Assert.Equal((AttributeQueryFallbackKind.RunTimeAssembly, "a reason"),
            Classify(reference, assemblyQueries: declined, assemblies: facts) is { } fallback ? (fallback.Kind, fallback.Detail) : default);
        Assert.Same(facts, declined.Facts);
        Assert.Null(Classify(reference, assemblyQueries: new AssemblyAcceptor(new RuntimeAssemblyAttributeQueryDecision.Unresolved()),
            assemblies: facts)!.Detail);
        Assert.Null(Classify(reference, assemblyQueries: declined)!.Detail);
        Assert.Null(Classify(reference, assemblies: facts)!.Detail);
        Assert.Equal(AttributeQueryFallbackKind.RunTimeAssembly, Classify(reference)!.Kind);
        // A member target is not the lowering's to explain.
        Assert.Equal(AttributeQueryFallbackKind.MemberTarget, Classify(new(Call(), Method(MemberInfo), Query,
            [new(AttributeValueKind.Unknown), Filter(Marker)]), assemblyQueries: declined, assemblies: facts)!.Kind);
    }

    private static AttributeQueryReference Reference(AttributeValueProof target, AttributeValueProof filter) =>
        new(Call(), Method(MemberInfo), Query, [target, filter]);

    private static AttributeValueProof Filter(CliTypeIdentity type) => new(AttributeValueKind.Type, type);

    private static CilInstruction Call() => new(0, 5, CilOperation.CallVirtual, new CilOperand.None());

    private static MethodInstanceModel Method(CliTypeIdentity declaring, CliTypeIdentity? first = null)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.SzArray(Attribute), [first ?? Object]);
        return new(new(new(CoreLib, 0x06000001), new(CoreLib, 0x02000001), "GetCustomAttributes", false, signature, 0), declaring, [],
            signature);
    }

    private static AttributeQueryFallback? Classify(AttributeQueryReference reference,
        Func<AttributeQueryCall, ImmutableArray<AttributeValueProof>, ResolvedAttributeQuery?>? resolve = null,
        Func<ResolvedAttributeQuery, AttributeQueryEntry>? plan = null, RuntimeTypeAttributeQueryDecision? decide = null,
        CliTypeIdentity[]? runtimeTypes = null, bool parameterInfo = true,
        IRuntimeAssemblyAttributeQueryAcceptor? assemblyQueries = null, RuntimeAssemblyFacts? assemblies = null) =>
        new AttributeQueryFallbackClassifier(new Resolver(resolve ?? ((_, _) => null)), new Planner(plan ?? (_ => null!)),
            new Acceptor(decide ?? new RuntimeTypeAttributeQueryDecision.NotRunTimeType()), new Definitions(), new Relationships(),
            Attribute, Object, AssemblyType, ModuleType, parameterInfo ? ParameterInfo : null, assemblyQueries)
            .Classify(reference, runtimeTypes ?? [], assemblies);

    private sealed class Resolver(Func<AttributeQueryCall, ImmutableArray<AttributeValueProof>, ResolvedAttributeQuery?> resolve)
        : IAttributeQueryResolver
    {
        public ResolvedAttributeQuery? Resolve(AttributeQueryCall call, ImmutableArray<AttributeValueProof> stack) => resolve(call, stack);
    }

    private sealed class Planner(Func<ResolvedAttributeQuery, AttributeQueryEntry> plan) : IAttributeQueryPlanner
    {
        public AttributeQueryEntry Plan(ResolvedAttributeQuery query) => plan(query);
    }

    private sealed class Acceptor(RuntimeTypeAttributeQueryDecision decision) : IRuntimeTypeAttributeQueryAcceptor
    {
        public RuntimeTypeAttributeQueryDecision Decide(AttributeQueryCall call, ImmutableArray<AttributeValueProof> stack,
            IEnumerable<CliTypeIdentity> runtimeTypes) => decision;
    }

    private sealed class AssemblyAcceptor(RuntimeAssemblyAttributeQueryDecision decision) : IRuntimeAssemblyAttributeQueryAcceptor
    {
        public RuntimeAssemblyFacts? Facts { get; private set; }

        public RuntimeAssemblyAttributeQueryDecision Decide(MethodInstanceModel method, AttributeQueryCall call,
            ImmutableArray<AttributeValueProof> stack, RuntimeAssemblyFacts assemblies)
        {
            Facts = assemblies;
            return decision;
        }
    }

    // Tagged`1 is generic; the rest are plain classes.
    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Program, 0x02000009), "Fixtures", identity.CanonicalName, false, [], []) { GenericArity = identity == Open ? 1 : 0 };
    }

    // Attributes derive from Attribute; the program's member class and ParameterInfo are MemberInfo-like receivers.
    private sealed class Relationships : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => new(
            candidate == target || candidate == Marker && target == Attribute || target == Object ||
            candidate == Answering && target == MemberInfo || candidate == ParameterInfo && target == MemberInfo ||
            candidate == RuntimeMember && target == MemberInfo || candidate.ElementType == Open && target == MemberInfo
                ? TypeRelationshipCharacteristics.Hierarchy
                : TypeRelationshipCharacteristics.None);
    }
}
