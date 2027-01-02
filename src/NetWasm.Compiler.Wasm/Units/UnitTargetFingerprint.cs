// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// What every method's emission depends on without asking for it by key: the compile's emission policy, the runtime
/// imports it selected, interop, the shared arrays, unmanaged calli sites and the core library's member invokers. A unit
/// is reused only while all of it is unchanged. It names none of the program's own methods, so an edit that adds a
/// method or a type leaves it alone; the plans that do name them (<see cref="InstructionModulePlans"/>), layouts, sites,
/// guards and stack-trace ids are recorded where a method reads them.
/// </summary>
internal static class UnitTargetFingerprint
{
    // One answer per compile: every method's view shares the target's function map.
    private static readonly ConditionalWeakTable<FunctionIndexMap, StrongBox<UnitAnswer>> Cache = new();

    public static UnitAnswer Of(InstructionModuleTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return Cache.GetValue(target.FunctionIndices, _ => new(Compute(target))).Value;
    }

    private static UnitAnswer Compute(InstructionModuleTarget target)
    {
        var answer = new UnitFingerprintBuilder();
        // Emission policy.
        answer.Add(target.BranchPrefixDuplication.ToString());
        answer.Add(target.EnableAggregateReferenceLanes);
        answer.Add(target.EnableArrayMetadataCaching);
        answer.Add(target.HoistArrayNullChecks);
        answer.Add(target.LoopRotation.ToString());
        answer.Add(target.EliminateArrayStoreChecks);
        answer.Add(target.ScalarCallPreservation.ToString());
        answer.Add(target.InlineSmallBlockOperations);
        answer.Add(target.RelaxedSimd);
        answer.Add(target.InlineArrayData);
        answer.Add(target.InlineObjectAllocation);
        answer.Add(target.ReachesFilters);
        answer.Add(target.CreatesBoundedArrays);
        answer.Add(target.CollectManagedMethodMemoryMetrics);
        answer.Add(target.EnableAddressTakenAggregatePromotion);
        // GetType of an object of unknown type checks for the shared arrays and calls their GetType.
        answer.Add(target.SharedArrays is not null);
        if (target.SharedArrays is { } shared)
        {
            answer.Add(shared.Types.Length);
            foreach (var type in shared.Types) answer.Add(type);
            answer.Add(shared.TypeOf.CanonicalName);
        }
        // A program without a runtime allocates with its library's methods, and checks its array stores against a list.
        answer.Add(target.LibraryAllocations.Object.IsPresent);
        answer.Add(target.LibraryAllocations.Array.IsPresent);
        answer.Add(target.LibraryAllocations.ThrownExceptionRelease.IsPresent);
        answer.Add(target.ArrayStores.Length);
        foreach (var (elementTypeId, stored) in target.ArrayStores)
        {
            answer.Add(elementTypeId);
            answer.Add(stored.Length);
            foreach (var run in stored)
            {
                answer.Add(run.IsOneType);
                answer.Add(run.First);
                answer.Add(run.Last);
            }
        }
        // Runtime imports and helpers.
        var runtime = target.RuntimeImportSelection;
        answer.Add(runtime.ModuleProfile.ToString());
        answer.Add(runtime.IncludeTerminalExceptionReporter);
        answer.Add(runtime.IncludeStackTrace);
        answer.Add(runtime.IncludeExceptionCapture);
        answer.Add(runtime.IncludeEphemeronHandles);
        answer.Add(runtime.IncludeTerminalExceptionRaise);
        answer.Add(runtime.IncludeFinalization);
        answer.Add(runtime.IncludeWeakHandles);
        answer.Add(runtime.IncludeRandomSeed);
        answer.Add(runtime.IncludeArraySetValue);
        answer.Add(runtime.IncludeObjectClone);
        answer.Add(runtime.IncludeUnhandledExceptionHint);
        answer.Add(runtime.IncludeUninitializedArrays);
        answer.Add(runtime.IncludeReferenceWriteBarrier);
        answer.Add(runtime.IncludeObjectGeneration);
        answer.Add(runtime.IncludeEventLoopCollection);
        answer.Add(runtime.IncludeYoungCollection);
        answer.Add(runtime.IncludeSharedArrays);
        answer.Add(runtime.IncludeDispatchMissReport);
        answer.Add(runtime.IncludeStartupSnapshot);
        answer.Add(runtime.IncludeCheckedAccess);
        answer.Add(runtime.IncludeStackTraceRenaming);
        answer.Add(runtime.IncludeTypeExtension);
        answer.Add(runtime.IncludeUnobservedTaskReport);
        answer.Add(runtime.HasJavaScriptHost);
        answer.Add(runtime.IncludeEntryTests);
        answer.Add(target.FunctionIndices.ManagedThrowFunctionIndex.IsPresent);
        answer.Add(target.FunctionIndices.ManagedRethrowFunctionIndex.IsPresent);
        answer.Add(target.FunctionIndices.FirstRuledOutThrow.IsPresent);
        // Interop.
        var interop = target.InteropImports;
        answer.Add(interop.Imports.Length);
        foreach (var import in interop.Imports) answer.Add(import);
        answer.Add(interop.StringLength.IsPresent);
        answer.Add(interop.CopyStringUtf16.IsPresent);
        answer.Add(interop.ReleaseHandle.IsPresent);
        answer.Add(interop.ReleaseSubscription.IsPresent);
        answer.Add(interop.UseJavaScriptExportBoundary);
        answer.Add(interop.RequiresExportFailure);
        answer.Add(interop.Conversions.Count);
        foreach (var (name, value) in interop.Conversions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            answer.Add(name);
            answer.Add(value);
        }
        // Unmanaged calli sites, by signature.
        var callSites = target.MethodPlans.NativeImports.CallSites;
        answer.Add(callSites.Trampolines.Length);
        foreach (var trampoline in callSites.Trampolines)
        {
            answer.Add(trampoline.Symbol);
            answer.Add(trampoline.Index.Value);
        }
        answer.Add(callSites.BySignature.Count);
        foreach (var (key, lowering) in callSites.BySignature.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            answer.Add(key);
            answer.Add(lowering.Lowering.ToString());
            answer.Add(lowering.Trampoline.Symbol);
        }
        // Finalizable types and delegate types are recorded where they are read.
        answer.Add(target.Finalization.UsesExplicitFinalizationApi);
        // The core library's methods that run members and delegates: every call asks whether its callee is one.
        Add(ref answer, target.MethodPlans.MemberExecution.MethodInvokers);
        Add(ref answer, target.MethodPlans.MemberExecution.DelegateInvokers);
        return answer.Answer();
    }

    private static void Add(ref UnitFingerprintBuilder answer, ImmutableHashSet<EntityKey> invokers)
    {
        answer.Add(invokers.Count);
        foreach (var invoker in invokers.Select(UnitQueryKeys.Of).Order(StringComparer.Ordinal)) answer.Add(invoker);
    }
}
