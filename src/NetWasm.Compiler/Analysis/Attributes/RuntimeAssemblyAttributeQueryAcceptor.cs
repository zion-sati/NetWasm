// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

internal interface IRuntimeAssemblyAttributeQueryAcceptor
{
    // Decides a query call at its validated stack against the Assembly objects the program can hold.
    RuntimeAssemblyAttributeQueryDecision Decide(MethodInstanceModel method, AttributeQueryCall call,
        ImmutableArray<AttributeValueProof> stack, RuntimeAssemblyFacts assemblies);
}

// Strategy: the one decision on a query whose target is an assembly known only at run time (a parameter, field or return
// typed Assembly, such as the assembly a library is handed to read its version from), which the reducer acts on and the
// final program's report explains, so the two never disagree. The program's assemblies are a finite set the compile
// knows, so a query with one sealed attribute type as its filter is a switch over those of them that carry it: each case
// builds only that attribute, as a query on typeof(T).Assembly would, and roots nothing else. A filter that takes more
// than one attribute type keeps the run-time path: it would build every matching attribute of every assembly.
internal sealed class RuntimeAssemblyAttributeQueryAcceptor(
    IAttributeQueryResolver resolver,
    IAttributeQueryPlanner planner,
    CliTypeIdentity assemblyType,
    MethodInstanceModel typeAssembly,
    MethodInstanceModel entryAssembly,
    MethodInstanceModel findAssembly) : IRuntimeAssemblyAttributeQueryAcceptor
{
    private readonly IAttributeQueryResolver _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    private readonly IAttributeQueryPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly CliTypeIdentity _assemblyType = assemblyType ?? throw new ArgumentNullException(nameof(assemblyType));
    private readonly MethodInstanceModel _typeAssembly = typeAssembly ?? throw new ArgumentNullException(nameof(typeAssembly));
    private readonly MethodInstanceModel _entryAssembly = entryAssembly ?? throw new ArgumentNullException(nameof(entryAssembly));
    private readonly MethodInstanceModel _findAssembly = findAssembly ?? throw new ArgumentNullException(nameof(findAssembly));

    // Each assembly's plan, kept: the reducing closure asks again after every round.
    private readonly ConcurrentDictionary<(AssemblyIdentity Assembly, CliTypeIdentity Filter, AttributeQueryOperation Operation),
        (AttributeQueryEntry? Entry, string? Failure)> _plans = new();

    public RuntimeAssemblyAttributeQueryDecision Decide(MethodInstanceModel method, AttributeQueryCall call,
        ImmutableArray<AttributeValueProof> stack, RuntimeAssemblyFacts assemblies)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(assemblies);
        if (stack.IsDefault || stack.Length < call.ArgumentCount)
        {
            throw new ArgumentException("Query arguments must have validated stack entries.", nameof(stack));
        }
        var start = stack.Length - call.ArgumentCount;
        // The target's static type: the receiver's for a target's own query, the first parameter's otherwise. Every value
        // the call takes there is an Assembly or null; a null the analysis proves throws as desktop does.
        var target = call.Api == AttributeQueryApiKind.Instance
            ? method.DeclaringType
            : method.Signature.ParameterSignatureTypes[0];
        if (stack[start].Kind != AttributeValueKind.Unknown || !target.Equals(_assemblyType))
        {
            return new RuntimeAssemblyAttributeQueryDecision.NotRunTimeAssembly();
        }
        // The compile-time resolver checks the filter with a stand-in assembly target.
        if (_resolver.Resolve(call, stack.SetItem(start, new(AttributeValueKind.Assembly, Assembly: _assemblyType.Assembly)))
            is not { Broad: false } query)
        {
            return new RuntimeAssemblyAttributeQueryDecision.Unresolved();
        }
        if (assemblies.OwnAssemblyClass is not null)
        {
            return new RuntimeAssemblyAttributeQueryDecision.Declined(
                "the program creates an Assembly class of its own, which answers the query itself");
        }
        var cases = ImmutableArray.CreateBuilder<RuntimeAssemblyAttributeCase>();
        foreach (var assembly in assemblies.Assemblies)
        {
            var plan = _plans.GetOrAdd((assembly, query.Filter, query.Call.Operation), _ =>
            {
                try
                {
                    // Planned without the call's inheritance constant, which the planner would leave the other result
                    // empty for: the plan serves every call with this filter, and the dispatch picks the result its
                    // call reaches.
                    return (_planner.Plan(query with { TargetAssembly = assembly, InheritConstant = null }), null);
                }
                catch (CompilerException exception)
                {
                    return (null, exception.Diagnostic.Message);
                }
            });
            if (plan.Failure is { } failure)
            {
                return new RuntimeAssemblyAttributeQueryDecision.Declined(
                    $"an attribute it selects on assembly {assembly.Name} cannot be built: {failure}");
            }
            // An assembly has no base to inherit from, so its direct and inherited results are the same.
            if (plan.Entry!.Direct is AttributeExistenceResult { IsDefined: false } or
                AttributeRetrievalResult { Attributes.IsEmpty: true })
            {
                continue;
            }
            cases.Add(new(assembly, Comparand(assembly, assemblies), plan.Entry));
        }
        return new RuntimeAssemblyAttributeQueryDecision.Answered(query with { TargetAssembly = null }, cases.ToImmutable());
    }

    // The instructions that push the assembly's one Assembly object, as the program itself reaches it: through a type it
    // has at run time, as the entry assembly, or by name from the program's list (RuntimeAssemblyFacts.Assemblies holds
    // only assemblies that one of these reaches).
    private ImmutableArray<(CilOperation Operation, CilOperand Operand)> Comparand(AssemblyIdentity assembly,
        RuntimeAssemblyFacts assemblies) =>
        assemblies.TypeOf.TryGetValue(assembly, out var type)
            ? [(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type)),
               (CilOperation.MaterializeType, new CilOperand.TypeIdentity(type)),
               (CilOperation.CallVirtual, new CilOperand.MethodInstance(_typeAssembly))]
            : assembly.Equals(assemblies.Entry)
                ? [(CilOperation.Call, new CilOperand.MethodInstance(_entryAssembly))]
                : [(CilOperation.LoadString, new CilOperand.UserString(assembly.Name)),
                   (CilOperation.Call, new CilOperand.MethodInstance(_findAssembly))];
}
