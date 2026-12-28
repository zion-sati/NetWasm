// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class MemberReachabilityExpander(
    IMemberDescriptorPlanner memberDescriptors,
    IMemberExecutionDemandClassifier memberExecutionDemands,
    IMemberExecutionPlanner memberExecutions,
    IMemberDispatchTargetExpander dispatchTargets,
    IDispatchTargetBodyClassifier bodies) : IMemberReachabilityExpander
{
    private readonly IMemberDescriptorPlanner _memberDescriptors = memberDescriptors ??
        throw new ArgumentNullException(nameof(memberDescriptors));
    private readonly IMemberExecutionDemandClassifier _memberExecutionDemands = memberExecutionDemands ??
        throw new ArgumentNullException(nameof(memberExecutionDemands));
    private readonly IMemberExecutionPlanner _memberExecutions = memberExecutions ??
        throw new ArgumentNullException(nameof(memberExecutions));
    private readonly IMemberDispatchTargetExpander _dispatchTargets = dispatchTargets ??
        throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IDispatchTargetBodyClassifier _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public void Expand(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var memberDescriptorPlan = _memberDescriptors.Build(
            new MemberDescriptorPlanningRequest(
                session.State.MethodDescriptors.ToImmutable(),
                session.State.FieldDescriptors.ToImmutable(),
                IncludePropertyAssociations: true,
                IncludeNames: session.State.RequiresMemberNames));
        foreach (var method in New(memberDescriptorPlan.Methods, session.State.MethodDescriptors))
        {
            session.AddMethodDescriptor(method);
        }
        foreach (var field in New(memberDescriptorPlan.Fields, session.State.FieldDescriptors))
        {
            session.AddFieldDescriptor(field);
        }
        foreach (var property in InOrder(memberDescriptorPlan.Properties))
        {
            session.AddPropertyDescriptor(property);
        }
        foreach (var type in memberDescriptorPlan.RequiredTypes.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal))
        {
            session.AddDescriptorType(type);
        }
        session.State.NamedMemberDescriptors.UnionWith(
            memberDescriptorPlan.NamedDescriptors);
        session.State.Strings.UnionWith(memberDescriptorPlan.NameStrings);
        // Only the methods that ask for member execution shape its plan, and a method reached stays reached, so each
        // expansion reads only the methods reached since the last for them.
        var reached = session.State.MethodInstanceOrder;
        for (var index = session.MemberExecutionMethodsRead; index < reached.Count; index++)
        {
            if (_memberExecutionDemands.Classify(reached[index]) is not null) session.MemberExecutionDemands.Add(reached[index]);
        }
        session.MemberExecutionMethodsRead = reached.Count;
        var memberExecution = _memberExecutions.Plan(
            session.MemberExecutionDemands,
            session.State.MethodDescriptors.Values,
            session.State.FieldDescriptors.Values);
        if (memberExecution.UnsupportedTarget is not null)
        {
            session.EnqueueGenerated(memberExecution.UnsupportedTarget);
        }
        if (memberExecution.DelegateInvocation is { } delegateInvocation)
        {
            session.EnqueueGenerated(delegateInvocation.UnsupportedTarget);
            session.EnqueueGenerated(delegateInvocation.ArgumentTarget);
            session.EnqueueGenerated(delegateInvocation.ParameterCountTarget);
            session.EnqueueGenerated(delegateInvocation.InvocationTarget);
            foreach (var method in InOrder(delegateInvocation.Methods))
            {
                foreach (var parameter in method.Signature.ParameterSignatureTypes)
                {
                    session.AddMemberExecutionValue(
                        parameter.StackKind == CliValueKind.ManagedAddress
                            ? parameter.ElementType!
                            : parameter);
                }
                session.AddMemberExecutionValue(method.Signature.ReturnSignatureType);
            }
        }
        var plannedExecutions = memberExecution.Methods.ToBuilder();
        foreach (var execution in InOrder(memberExecution.Methods))
        {
            MethodInstanceModel method = execution.Callee;
            if (method.Definition.Name == ".ctor")
            {
                // New runs the constructor on an object or box the intrinsic allocates.
                session.VisitGenerated(CilOperation.NewObject, method);
                session.AddAllocatedType(method.DeclaringType);
            }
            else if (!execution.RequiresDispatch)
            {
                session.VisitGenerated(CilOperation.Call, method);
                // A method the compiler replaces at its calls has no function: this call runs the one a delegate to it does.
                if (!_bodies.RunsAsBody(method)) session.AddCallable(method);
            }
            else
            {
                plannedExecutions[execution.Descriptor.CanonicalName] = execution with
                {
                    Targets = _dispatchTargets.Expand(session, method),
                };
            }
            foreach (var parameter in method.Signature.ParameterSignatureTypes)
            {
                session.AddMemberExecutionValue(parameter);
            }
            session.AddMemberExecutionValue(method.Signature.ReturnSignatureType);
            if (!method.Definition.IsStatic && method.DeclaringType.IsValueType)
            {
                // The receiver arrives boxed, and the intrinsic checks the box's type.
                session.AddMemberExecutionValue(method.DeclaringType);
            }
        }
        foreach (var field in InOrder(memberExecution.Fields))
        {
            session.VisitField(field);
            session.AddMemberExecutionValue(field.FieldType);
            if (!field.Definition.IsStatic && field.DeclaringType.IsValueType)
            {
                session.AddMemberExecutionValue(field.DeclaringType);
            }
        }
        session.State.MemberExecution = memberExecution with
        {
            Methods = plannedExecutions.ToImmutable(),
        };
    }

    // A plan's members by name: the closure reaches them in the order they are added, and the plan's dictionaries list
    // them in one that differs between two runs of the compiler.
    private static IEnumerable<T> InOrder<T>(IEnumerable<KeyValuePair<string, T>> members) =>
        members.OrderBy(static member => member.Key, StringComparer.Ordinal).Select(static member => member.Value);

    // Each expansion plans every descriptor again, and only those the closure lacks add to it.
    private static IEnumerable<T> New<T>(ImmutableDictionary<string, T> planned, IReadOnlyDictionary<string, T> known) =>
        InOrder(planned.Where(member => !known.ContainsKey(member.Key)));
}
