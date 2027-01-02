// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.IntermediateRepresentation.Members;

// Descriptor is the member a tree names, and Callee the method that runs for it: the member itself unless its result can't
// be allocated before it runs.
public sealed record MemberMethodExecutionPlan(
    MethodInstanceModel Descriptor,
    MethodInstanceModel Callee,
    bool RequiresDispatch,
    ImmutableArray<DispatchTargetModel> Targets);

public sealed record DelegateDynamicInvokePlan(
    ImmutableDictionary<string, MethodInstanceModel> Methods,
    ImmutableHashSet<EntityKey> Invokers,
    MethodInstanceModel UnsupportedTarget,
    MethodInstanceModel ArgumentTarget,
    MethodInstanceModel ParameterCountTarget,
    MethodInstanceModel InvocationTarget);

public sealed record MemberExecutionPlan(
    ImmutableDictionary<string, MemberMethodExecutionPlan> Methods,
    ImmutableDictionary<string, FieldInstanceModel> Fields,
    MethodInstanceModel? UnsupportedTarget)
{
    public ImmutableHashSet<EntityKey> MethodInvokers { get; init; } = [];

    public DelegateDynamicInvokePlan? DelegateInvocation { get; init; }

    public static MemberExecutionPlan Empty { get; } = new(
        ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty,
        ImmutableDictionary<string, FieldInstanceModel>.Empty,
        null);
}
