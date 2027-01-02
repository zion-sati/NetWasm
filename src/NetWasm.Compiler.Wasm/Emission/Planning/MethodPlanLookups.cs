// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>What a method's emission asks of <see cref="InstructionModulePlans"/>, one entry at a time.</summary>
internal sealed record MethodPlanLookups(
    IEntryLookup<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration> HostCallbacks,
    IEntryLookup<EntityKey, JavaScriptAsyncMethodBinding> JavaScriptAsyncBindings,
    IEntryLookup<string, ObjectArrayDelegateAdapterPlan> ObjectArrayDelegateAdapters,
    MemberExecutionReads MemberExecution,
    NativeImportLookups NativeImports,
    IEntryLookup<string, NativeCallbackMethodPlan> NativeCallbacks)
{
    public static MethodPlanLookups Of(InstructionModulePlans plans)
    {
        ArgumentNullException.ThrowIfNull(plans);
        return new(
            Lookups.Of(plans.HostCallbacks),
            Lookups.Of(plans.JavaScriptAsyncBindings),
            Lookups.Of(plans.ObjectArrayDelegateAdapters),
            MemberExecutionReads.Of(plans.MemberExecution),
            NativeImportLookups.Of(plans.NativeImports),
            Lookups.Of(plans.NativeCallbacks.ByMethodIdentity));
    }
}

/// <summary>
/// The member execution plan as a method reads it: whether a callee runs members or delegates, which every call asks and
/// which names only the core library's methods, and the plan itself, which only those callees' callers and bodies read.
/// </summary>
internal sealed record MemberExecutionReads(
    ImmutableHashSet<EntityKey> MethodInvokers,
    ImmutableHashSet<EntityKey> DelegateInvokers,
    IWholeRead<MemberExecutionPlan> Plan)
{
    public static MemberExecutionReads Of(MemberExecutionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return new(plan.MethodInvokers, plan.DelegateInvocation?.Invokers ?? [], Lookups.Whole(plan));
    }
}

/// <summary>A native call's import, looked up by the method it calls, and the unmanaged calli sites' lowerings.</summary>
internal sealed record NativeImportLookups(IEntryLookup<EntityKey, NativeMethodImport> ByMethod, NativeCallSitePlan CallSites)
{
    public static NativeImportLookups Of(NativeImportPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return new(Lookups.Of(plan.ByMethod), plan.CallSites);
    }
}
