// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// Mediator: an attribute query left in the settled program is answered there. One whose target inlining or a constant
// argument named is answered at compile time, as the lowering answers one its body names. One whose target is a Type
// known only at run time (t.GetCustomAttributes(typeof(X), inherit),
// Attribute.IsDefined(t, typeof(X)), t.GetCustomAttribute<X>()) becomes a switch over the run-time types of the
// reachable program that carry X, each answering as the compile-time lowering would; any other type answers as a type
// without X does. The run-time types are the closure's (a typeof, a GetType() result, an allocation), so the switch roots
// no type, and only the queried attribute type is constructed, only for the types that carry it.
//
// The closure grows as the switch's attribute constructors reach new code, so each round lowers a query again from the
// method's own body; a body whose cases are unchanged is left as it is, which ends the reduction. The rewritten body's
// constant branches then fold, as the specializer folds after the compile-time lowering: a body a reduction rewrote is
// not specialized again, so an attribute no reached type carries would answer null and leave the branch on it, and what
// only that branch reaches (System.Text.Json's polymorphism options, built only from a [JsonPolymorphic] that no type
// carries), in place. The body is also optimized again (OptimizesAgain): an answer of no attributes is an empty array,
// and only the optimizer's inlining of its enumerator lets a foreach over it go.
//
// A query whose target is an assembly known only at run time (Assembly.GetCustomAttribute<X>(), as a library reads its
// own version from an Assembly it is handed) becomes a switch over the program's assemblies that carry X, in the same
// way (RuntimeAssemblyAttributeQueryAcceptor). Without assemblyQueries and assemblyFacts (a core library without
// assembly sources) such a query keeps its run-time path.
internal sealed class RuntimeTypeAttributeQueryReducer(
    ICalledMethodResolver calls,
    IAttributeQueryClassifier classifier,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IAttributeProvenanceAnalyzer provenance,
    IRuntimeTypeAttributeQueryAcceptor acceptor,
    IAttributeQueryCompileTimeAnswerer answers,
    IRuntimeTypeAttributeDispatchBuilder dispatch,
    IAttributeQueryBodyRewriter bodies,
    MethodInstanceModel ambiguityConstructor,
    MethodInstanceModel nullReferenceConstructor,
    MethodInstanceModel argumentNullConstructor,
    IMethodRewriteRule folding,
    IRuntimeAssemblyAttributeQueryAcceptor? assemblyQueries = null,
    IRuntimeAssemblyFactsReader? assemblyFacts = null) : IReachableProgramReducer
{
    // What each round lowered, by method, for the next round. An entry holds only while the program carries its
    // rewrite: a later closure build (a second analysis of the same program) starts from the bodies as read, and its
    // rounds must lower them again rather than take the earlier build's rewrite as done.
    private readonly Dictionary<string, LoweredBody> _lowered = new(StringComparer.Ordinal);
    private readonly SelectedCallSites _queries = new(calls, method => classifier.Classify(method) is not null);

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        // Read again each round, as the closure can reach a new run-time type, assembly reader or entry point reader, and the cases
        // then grow. Only a query asks for them, and most programs' methods have none: an edit of one method would read every type.
        var runtimeTypes = new Lazy<ImmutableHashSet<CliTypeIdentity>>(() => program.RuntimeTypes.Concat(program.AllocatedTypes).ToImmutableHashSet());
        // Only assemblyQueries asks for them, and there is none without assemblyFacts.
        var assemblies = new Lazy<RuntimeAssemblyFacts>(() => assemblyFacts!.Read(program));
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .DistinctBy(body => body.Method.CanonicalName))
        {
            var name = method.Method.CanonicalName;
            var previous = _lowered.GetValueOrDefault(name) is { } lowered && Carries(method.Body, lowered) ? lowered : null;
            var source = previous?.Source ?? method.Body;
            var next = Lower(name, source, runtimeTypes, assemblies);
            if (next is null && previous is not null)
            {
                // A later round declines every query an earlier one answered (an attribute it now selects cannot be built,
                // or the program now creates an Assembly class of its own): the body goes back to the calls, which keep
                // their run-time paths and are reported (NW1019).
                _lowered.Remove(name);
                result.Add(name, previous.Source);
                continue;
            }
            if (next is null || previous is not null && previous.Cases.SequenceEqual(next.Cases))
            {
                continue;
            }
            _lowered[name] = next;
            result.Add(name, next.Body);
        }
        return result.ToImmutable();
    }

    private LoweredBody? Lower(string name, CilMethodBody body, Lazy<ImmutableHashSet<CliTypeIdentity>> runtimeTypes,
        Lazy<RuntimeAssemblyFacts> assemblies)
    {
        var sites = _queries.Of(name, body);
        if (sites.IsEmpty)
        {
            return null;
        }
        var queries = sites.Select(site => (site.Instruction, site.Method, Call: classifier.Classify(site.Method)!));
        var proofs = provenance.Analyze(stacks.Validate(graphs.Build(body)));
        var replacements = ImmutableDictionary.CreateBuilder<int, AttributeCilFragment>();
        var cases = ImmutableArray.CreateBuilder<string>();
        var answeredOffsets = ImmutableHashSet.CreateBuilder<int>();
        var asked = body.AskedAttributes.ToBuilder();
        var nextLocal = body.Locals.Length;
        foreach (var (instruction, method, call) in queries)
        {
            if (!proofs.TryGetValue(instruction.Offset, out var stack))
            {
                continue;
            }
            AttributeCilFragment fragment;
            switch (acceptor.Decide(call, stack, runtimeTypes.Value))
            {
                case RuntimeTypeAttributeQueryDecision.Answered { Query: var query, Cases: var found }:
                    fragment = dispatch.Build(new(call, ArgumentTypes(method),
                        ImmutableArray<RuntimeAttributeCase>.CastUp(found), Otherwise(query),
                        query.InheritConstant, query.ResultArrayType, ambiguityConstructor,
                        method.Definition.IsStatic ? argumentNullConstructor : nullReferenceConstructor,
                        method.Definition.IsStatic ? "element" : null, nextLocal));
                    cases.Add($"{instruction.Offset}:{string.Join(",", found.Select(found => found.Type.CanonicalName))}");
                    asked.Add(query.Filter);
                    break;
                // Inlining or a constant argument named the target of a query whose own body did not: it is answered at
                // compile time here, as the lowering answers one its body names, so every level answers it alike. An
                // attribute that cannot be built leaves it to its run-time path, as for a run-time Type.
                case RuntimeTypeAttributeQueryDecision.NotRunTimeType when
                    answers.Answer(call, stack, nextLocal) is AttributeQueryAnswer.Answered { Fragment: var answered }:
                    fragment = answered;
                    cases.Add($"{instruction.Offset}:compile time");
                    break;
                // An assembly known only at run time: a switch over the program's assemblies that carry the attribute.
                // Its cases are named by assembly: a comparand an earlier round chose stays valid as the program grows.
                case RuntimeTypeAttributeQueryDecision.NotRunTimeType when assemblyQueries?.Decide(method, call, stack,
                    assemblies.Value) is RuntimeAssemblyAttributeQueryDecision.Answered { Query: var query, Cases: var found }:
                    fragment = dispatch.Build(new(call, ArgumentTypes(method),
                        ImmutableArray<RuntimeAttributeCase>.CastUp(found), Otherwise(query),
                        query.InheritConstant, query.ResultArrayType, ambiguityConstructor,
                        method.Definition.IsStatic ? argumentNullConstructor : nullReferenceConstructor,
                        method.Definition.IsStatic ? "element" : null, nextLocal));
                    cases.Add($"{instruction.Offset}:assemblies {string.Join(",", found.Select(found => found.Assembly.Name))}");
                    break;
                // A query this declines keeps its run-time path; the settled program's report says why (NW1019).
                default:
                    continue;
            }
            replacements.Add(instruction.Offset, fragment);
            answeredOffsets.Add(instruction.SourceOffset);
            nextLocal += fragment.LocalTypes.Length;
        }
        return replacements.Count == 0
            ? null
            : new(body, folding.Rewrite(bodies.Rewrite(body, replacements.ToImmutable())) with { OptimizesAgain = true, AskedAttributes = asked.ToImmutable() },
                cases.ToImmutable(), answeredOffsets.ToImmutable());
    }

    // The call's arguments as its signature types them: the receiver first for an instance method.
    private static ImmutableArray<CliTypeIdentity> ArgumentTypes(MethodInstanceModel method) => method.Definition.IsStatic
        ? method.Signature.ParameterSignatureTypes
        : [method.DeclaringType, .. method.Signature.ParameterSignatureTypes];

    // What a run-time type without the attribute answers: false, null or an empty array.
    private static AttributeQueryEntry Otherwise(ResolvedAttributeQuery query)
    {
        AttributeQueryResult none = query.Call.Operation == AttributeQueryOperation.IsDefined
            ? new AttributeExistenceResult(false)
            : new AttributeRetrievalResult([]);
        return new(null, query.Filter, none, none);
    }

    // Whether the body carries the rewrite: none of the queries the rewrite answered is still a call in it.
    private bool Carries(CilMethodBody body, LoweredBody lowered) => !body.Instructions.Any(instruction =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
        lowered.Answered.Contains(instruction.SourceOffset) &&
        calls.Resolve(instruction) is { } method && classifier.Classify(method) is not null);

    private sealed record LoweredBody(CilMethodBody Source, CilMethodBody Body, ImmutableArray<string> Cases,
        ImmutableHashSet<int> Answered);
}
