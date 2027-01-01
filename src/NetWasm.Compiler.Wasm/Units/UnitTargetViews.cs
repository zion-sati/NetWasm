// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A method's view of the module target whose keyed maps record each entry the method
/// looks up: call sites, callees' by-ref effects, dispatch and type-test sites and root maps.
/// </summary>
internal static class UnitTargetViews
{
    public static InstructionModuleTarget Recording(
        InstructionModuleTarget target, IUnitDependencyRecorder recorder)
    {
        // Every method's emission depends on the module's policy and imports.
        recorder.Record(UnitQueryKind.TargetPlans, "", UnitTargetFingerprint.Of(target), target);
        return View(target, new RecordingTargetMaps(recorder));
    }

    // The function indices a method's emission writes as values are recorded; call
    // operands are rebound by symbol.
    public static IFunctionIndexResolver Recording(IFunctionIndexResolver indices, IUnitDependencyRecorder recorder) =>
        new RecordingFunctionIndexResolver(indices, recorder);

    // The target as a compile that replays the last one's answers sees it: its plans as kept,
    // and each map answered from the units' answers; a guard's function index and the method plans from the plans.
    public static InstructionModuleTarget Replay(InstructionModuleTarget plans, UnitAnswers answers, ImmutableArray<CliTypeIdentity> addedDelegates)
    {
        var view = View(plans, new ReplayTargetMaps(answers));
        return view with
        {
            DelegateTypes = new ExtendedTypeRead(view.DelegateTypes, addedDelegates),
            StaticInitializerGuards = new ReplayStaticInitializerGuards(view.StaticInitializerGuards,
                plans.ModuleData.StaticInitializerFunctions),
            // The kept plans hold these whole, so the units keep no values for them.
            MethodPlans = plans.MethodPlans,
        };
    }

    // Every map of the target a method's emission looks entries up in, with the query that
    // records or replays each lookup.
    private static InstructionModuleTarget View(InstructionModuleTarget target, IUnitTargetMaps maps) => target with
    {
        CallableMethods = maps.Answer(target.CallableMethods, UnitQueryKind.CallableMethods, UnitTargetAnswers.CallableMethods),
        DelegateTypes = maps.Answer(target.DelegateTypes, UnitQueryKind.DelegateTypes, UnitTargetAnswers.DelegateTypes),
        FinalizableTypes = maps.Answer(target.FinalizableTypes, UnitQueryKind.Finalizable, static type => type.Type.CanonicalName),
        ManagedCallSites = maps.Answer(target.ManagedCallSites, UnitQueryKind.ManagedCallSite,
            static key => $"{key.Caller.CanonicalName}@{key.InstructionOffset:x8}",
            static (ref answer, site) => answer.Add(site)),
        DispatchCallSites = maps.Answer(target.DispatchCallSites, UnitQueryKind.DispatchCallSite,
            static key => key, static (ref answer, site) => answer.Add(site)),
        TypeTestSites = maps.Answer(target.TypeTestSites, UnitQueryKind.TypeTestSite,
            static key => key, static (ref answer, site) => answer.Add(site)),
        TypeTests = maps.Answer(target.TypeTests, UnitQueryKind.TypeTestRuns, static key => key, UnitTargetAnswers.Add),
        ManagedByRefEffects = maps.Answer(target.ManagedByRefEffects, UnitQueryKind.ByRefEffects,
            static key => key, static (ref answer, effects) => answer.Add(effects)),
        RootMaps = maps.Answer(target.RootMaps, UnitQueryKind.RootMap,
            static key => key, static (ref answer, map) => answer.Add(map)),
        StackTraceLookups = new(
            maps.Answer(target.StackTraceLookups.DirectMethodIds, UnitQueryKind.StackTraceDirectMethodId,
                UnitQueryKeys.Of, static (ref answer, id) => answer.Add(new ProgramNumber(ProgramNumberKind.TracedMethod, id))),
            maps.Answer(target.StackTraceLookups.ConstructedMethodIds, UnitQueryKind.StackTraceConstructedMethodId,
                static key => key, static (ref answer, id) => answer.Add(new ProgramNumber(ProgramNumberKind.TracedMethod, id))),
            maps.Answer(target.StackTraceLookups.LocationSymbols, UnitQueryKind.StackTraceLocationSymbols,
                UnitTargetKeys.TracedMethod,
                static (ref answer, symbols) =>
                {
                    answer.Add(symbols.Length);
                    foreach (var symbol in symbols)
                    {
                        answer.Add(symbol.Offset);
                        answer.Add(new ProgramNumber(ProgramNumberKind.TracedLocation, symbol.SymbolId));
                    }
                })),
        MethodPlans = new(
            maps.Answer(target.MethodPlans.HostCallbacks, UnitQueryKind.HostCallback,
                UnitTargetKeys.HostCallback, UnitTargetAnswers.Add),
            maps.Answer(target.MethodPlans.JavaScriptAsyncBindings, UnitQueryKind.JavaScriptAsyncBinding,
                UnitQueryKeys.Of, UnitTargetAnswers.Add),
            maps.Answer(target.MethodPlans.ObjectArrayDelegateAdapters, UnitQueryKind.ObjectArrayDelegateAdapter,
                static key => key, UnitTargetAnswers.Add),
            target.MethodPlans.MemberExecution with
            {
                Plan = maps.Answer(target.MethodPlans.MemberExecution.Plan, UnitQueryKind.MemberExecution,
                    UnitTargetAnswers.MemberExecution),
            },
            target.MethodPlans.NativeImports with
            {
                ByMethod = maps.Answer(target.MethodPlans.NativeImports.ByMethod, UnitQueryKind.NativeImport,
                    UnitQueryKeys.Of, UnitTargetAnswers.Add),
            },
            maps.Answer(target.MethodPlans.NativeCallbacks, UnitQueryKind.NativeCallback,
                static key => key, UnitTargetAnswers.Add)),
        StaticInitializerGuards = maps.Answer(target.StaticInitializerGuards, UnitQueryKind.StaticInitializerGuard,
            static key => key, static (ref answer, guard) =>
            {
                // The guard's function index is relocated by symbol like any call.
                answer.Add(guard.Address);
                answer.Add(guard.Direct is { } direct ? UnitQueryKeys.Of(direct) : null);
                answer.Add(guard.Constructed);
            }),
        ExceptionMetadata = maps.Answer(target.ExceptionMetadata, UnitQueryKind.ExceptionMetadata,
            UnitTargetKeys.ExceptionGroup, static (ref answer, metadata) =>
            {
                answer.Add(metadata.Address);
                answer.Add(metadata.ClauseCount);
                answer.Add(metadata.HasFilters);
            }),
    };
}
