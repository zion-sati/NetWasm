// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Analysis.MemberExecution;

namespace NetWasm.Compiler.Analysis;

internal sealed class MemberExecutionPlanner(
    IMemberExecutionDemandClassifier demands,
    IMemberCalleeResolver callees,
    IMemberMethodSupportChecker methodSupport,
    IMemberFieldSupportChecker fieldSupport,
    IDelegateInvokeSupportChecker delegateSupport,
    IMemberSupportTargetResolver targets) : IMemberExecutionPlanner
{
    private readonly IMemberExecutionDemandClassifier _demands = demands ??
        throw new ArgumentNullException(nameof(demands));
    private readonly IMemberCalleeResolver _callees = callees ??
        throw new ArgumentNullException(nameof(callees));
    private readonly IMemberMethodSupportChecker _methodSupport = methodSupport ??
        throw new ArgumentNullException(nameof(methodSupport));
    private readonly IMemberFieldSupportChecker _fieldSupport = fieldSupport ??
        throw new ArgumentNullException(nameof(fieldSupport));
    private readonly IDelegateInvokeSupportChecker _delegateSupport = delegateSupport ??
        throw new ArgumentNullException(nameof(delegateSupport));
    private readonly IMemberSupportTargetResolver _targets = targets ??
        throw new ArgumentNullException(nameof(targets));

    public MemberExecutionPlan Plan(
        IEnumerable<MethodInstanceModel> reachableMethods,
        IEnumerable<MethodInstanceModel> methodDescriptors,
        IEnumerable<FieldInstanceModel> fieldDescriptors)
    {
        ArgumentNullException.ThrowIfNull(reachableMethods);
        ArgumentNullException.ThrowIfNull(methodDescriptors);
        ArgumentNullException.ThrowIfNull(fieldDescriptors);
        var demands = reachableMethods
            .Select(method => (method.Definition.Key, Intrinsic: _demands.Classify(method)))
            .Where(demand => demand.Intrinsic is not null)
            .ToArray();
        var demand = demands.Select(item => item.Intrinsic).ToHashSet();
        if (demand.Count == 0)
        {
            return MemberExecutionPlan.Empty;
        }

        var plannedMethods = demand.Contains(RuntimeIntrinsic.MemberExecuteMethod)
            ? methodDescriptors
                .Select(method => (Descriptor: method, Callee: _callees.Resolve(method)))
                .Where(member => _methodSupport.Check(member.Callee))
                .DistinctBy(member => member.Descriptor.CanonicalName)
                .OrderBy(member => member.Descriptor.CanonicalName, StringComparer.Ordinal)
                .ToImmutableDictionary(
                    member => member.Descriptor.CanonicalName,
                    member => new MemberMethodExecutionPlan(
                        member.Descriptor,
                        member.Callee,
                        RequiresDispatch(member.Callee),
                        []),
                    StringComparer.Ordinal)
            : ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty;
        var plannedFields = demand.Contains(RuntimeIntrinsic.MemberReadField) ||
            demand.Contains(RuntimeIntrinsic.MemberWriteField)
            ? fieldDescriptors
                .Where(_fieldSupport.Check)
                .DistinctBy(field => field.CanonicalName)
                .OrderBy(field => field.CanonicalName, StringComparer.Ordinal)
                .ToImmutableDictionary(
                    field => field.CanonicalName,
                    StringComparer.Ordinal)
            : ImmutableDictionary<string, FieldInstanceModel>.Empty;
        var delegateInvocation = demand.Contains(RuntimeIntrinsic.DelegateDynamicInvoke)
            ? new DelegateDynamicInvokePlan(
                methodDescriptors
                    .Where(_delegateSupport.Check)
                    .DistinctBy(method => method.CanonicalName)
                    .OrderBy(method => method.CanonicalName, StringComparer.Ordinal)
                    .ToImmutableDictionary(
                        method => method.CanonicalName,
                        StringComparer.Ordinal),
                demands
                    .Where(item => item.Intrinsic == RuntimeIntrinsic.DelegateDynamicInvoke)
                    .Select(item => item.Key)
                    .ToImmutableHashSet(),
                _targets.Resolve("ThrowDynamicInvokeUnsupported", 0),
                _targets.Resolve("ThrowDynamicInvokeArgument", 0),
                _targets.Resolve("ThrowDynamicInvokeParameterCount", 0),
                _targets.Resolve("ThrowTargetInvocation", 1))
            : null;
        var memberSupport = demand.Contains(RuntimeIntrinsic.MemberExecuteMethod) ||
            demand.Contains(RuntimeIntrinsic.MemberReadField) ||
            demand.Contains(RuntimeIntrinsic.MemberWriteField)
                ? _targets.Resolve("ThrowUnsupported", 0)
                : null;
        return new(plannedMethods, plannedFields, memberSupport)
        {
            MethodInvokers = demands
                .Where(item => item.Intrinsic == RuntimeIntrinsic.MemberExecuteMethod)
                .Select(item => item.Key).ToImmutableHashSet(),
            DelegateInvocation = delegateInvocation,
        };
    }

    // A value type's methods need no dispatch: the type is sealed, and the call runs on the box's contents.
    private static bool RequiresDispatch(MethodInstanceModel method) =>
        method.Definition.IsVirtual && !method.DeclaringType.IsValueType;
}
