// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReachableProgramBuilder(
    IAllocationCapabilityAnalyzer allocationCapabilities,
    IManagedByRefEffectAnalyzer byRefEffects,
    IDelegateBindingPlanner delegateBindings,
    IObjectDispatchSharing objectDispatchSharing,
    IDispatchSiteTargetSelector siteTargets,
    IAdmittedDispatchTargetSelector admittedTargets,
    IAnalysisStepRecorder steps,
    Constants.IPreinitializedTypeResolver preinitializedTypes,
    bool verifiesRoundReuse = false) :
    IReachableProgramBuilder
{
    private readonly IAllocationCapabilityAnalyzer _allocationCapabilities = allocationCapabilities ??
        throw new ArgumentNullException(nameof(allocationCapabilities));
    private readonly IManagedByRefEffectAnalyzer _byRefEffects = byRefEffects ??
        throw new ArgumentNullException(nameof(byRefEffects));
    private readonly IDelegateBindingPlanner _delegateBindings = delegateBindings ??
        throw new ArgumentNullException(nameof(delegateBindings));
    private readonly IObjectDispatchSharing _objectDispatchSharing = objectDispatchSharing ??
        throw new ArgumentNullException(nameof(objectDispatchSharing));
    private readonly IDispatchSiteTargetSelector _siteTargets = siteTargets ??
        throw new ArgumentNullException(nameof(siteTargets));
    private readonly IAdmittedDispatchTargetSelector _admittedTargets = admittedTargets ??
        throw new ArgumentNullException(nameof(admittedTargets));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly Constants.IPreinitializedTypeResolver _preinitializedTypes = preinitializedTypes ??
        throw new ArgumentNullException(nameof(preinitializedTypes));

    // Each reduction round builds the program again; the sites' selections of an unchanged slot use carry over.
    private readonly DispatchTargetSelectionMemo _selections = new();

    public ReachableProgram Build(
        MethodDefinitionModel? entryPoint,
        ImmutableArray<ProgramExport> exports,
        ReachabilityLedgerSnapshot state,
        IDelegateTypeRecognizer delegateTypes,
        ITypeTestPlanner typeTestPlanner)
    {
        var methods = state.Methods;
        var constructedMethods = state.ConstructedMethods;
        // Every delegate type whose Invoke is called, directly or not, or whose address a delegate
        // binds, has an invoke helper.
        var delegateInvokeMethods = state.ManagedCallSites.Values
            .Where(site =>
                site.Target.Definition.Name == "Invoke" &&
                delegateTypes.Recognize(site.Target.DeclaringType))
            .Select(site => site.Target)
            .Concat(state.HostCallbacks.Select(callback => callback.Invoke))
            .Concat(state.MemberExecution.DelegateInvocation?.Methods.Values ?? []);
        // Root maps and delegate bindings read the ledger snapshot alone and run on one thread each, so they run beside
        // the call sites' analyses, which spread over every core themselves and run in turn. A failure is the one a run
        // of them in this order meets first: every analysis of the first lane comes before the other two. Their step
        // records overlap (IAnalysisStepRecorder).
        ProgramDictionary<string, DispatchCallSiteModel> dispatchCallSites = null!;
        ImmutableDictionary<string, TypeTestSiteModel> typeTestSites = null!;
        AllocationCapabilities capabilities = null!;
        ManagedByRefEffects managedByRefEffects = null!;
        ImmutableDictionary<EntityKey, MethodRootMap> rootMaps = null!;
        ImmutableDictionary<string, MethodRootMap> constructedRootMaps = null!;
        var plannedDelegateBindings = ImmutableArray<ManagedDelegateBinding>.Empty;
        Action[] lanes =
        [
            () =>
            {
                dispatchCallSites = _steps.Record("dispatch call sites", () => DispatchCallSites(state));
                typeTestSites = _steps.Record("type test sites", () => typeTestPlanner.Build(
                    methods.Values.Concat(constructedMethods.Values),
                    state.AllocatedTypes));
                capabilities = _steps.Record("allocation capabilities", () => _allocationCapabilities.Analyze(
                    new AllocationCapabilityAnalysisRequest(
                        methods,
                        constructedMethods,
                        dispatchCallSites)));
                managedByRefEffects = _steps.Record("by-ref effects", () => _byRefEffects.Analyze(
                    new ManagedByRefEffectAnalysisRequest(
                        methods,
                        constructedMethods,
                        dispatchCallSites)));
            },
            () => (rootMaps, constructedRootMaps) = _steps.Record("root maps", () => (
                methods.ToImmutableDictionary(
                    pair => pair.Key,
                    pair => EmptyRootMap(pair.Key)),
                constructedMethods.ToImmutableDictionary(
                    pair => pair.Key,
                    pair => EmptyRootMap(pair.Value.Method.Definition.Key),
                    StringComparer.Ordinal))),
            () => plannedDelegateBindings = _steps.Record("delegate bindings", () => _delegateBindings.Plan(
                delegateInvokeMethods,
                state.CallableMethods.Values)),
        ];
        _ = OrderedParallel.MapEach(lanes.Length, lane =>
        {
            lanes[lane]();
            return true;
        });
        var allocatingMethods = capabilities.Methods;
        var constructedAllocatingMethods =
            capabilities.ConstructedMethods;

        return _steps.Record("program model", () => new ReachableProgram(
            entryPoint,
            methods,
            state.Types,
            state.Fields,
            [
                ..state.StaticInitializers
                    .OrderBy(key => key.Assembly.Name, StringComparer.Ordinal)
                    .ThenBy(key => key.MetadataToken)
            ],
            state.Strings,
            exports,
            allocatingMethods,
            rootMaps,
            // A finalizer can be discovered first through another path (a dispatch slot or a base call) as an equal but
            // separately built model. The program's finalizer is the instance it compiles.
            state.Finalizers.ToImmutableDictionary(
                pair => pair.Key,
                pair => state.MethodInstances.TryGetValue(pair.Value.CanonicalName, out var instance)
                    ? instance
                    : pair.Value),
            state.ImplicitExceptions)
        {
            TypeDependencyPaths = state.TypeDependencyPaths,
            ImportDependencyPaths = state.ImportDependencyPaths,
            EnumMetadataRequirements = state.EnumMetadataRequirements,
            UninitializedObjectTypes = [.. state.UninitializedObjectTypes
                .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)],
            StructMarshallingTypes = [.. state.StructMarshallingTypes
                .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)],
            StructMarshallingFieldNames = state.StructMarshallingFieldNames,
            StructMarshallingConstructors = state.StructMarshallingConstructors,
            MethodContributions = state.Contributions,
            ModuleInitializers = [
                .. state.ModuleInitializers
                    .OrderBy(key => key.Assembly.Name, StringComparer.Ordinal)
                    .ThenBy(key => key.MetadataToken)
            ],
            // A module initializer runs at startup by its own call, which no preinitialization removes.
            PreinitializedTypes = state.StaticInitializers
                .Where(key => !state.ModuleInitializers.Contains(key))
                .Select(key => (Key: key, Type: _preinitializedTypes.Resolve(key)))
                .Where(static pair => pair.Type is not null)
                .ToImmutableDictionary(static pair => pair.Key, static pair => pair.Type!),
            ConstructedMethods = constructedMethods,
            MethodInstances = state.MethodInstances,
            ConstructedTypes = state.ConstructedTypes,
            RuntimeTypeDefinitions = state.RuntimeTypeDefinitions,
            RuntimeTypes = state.RuntimeTypes,
            ConstructedAllocatingMethods = constructedAllocatingMethods,
            ReturnsAfterCollectingMethods = capabilities.ReturnsAfterCollecting,
            ConstructedReturnsAfterCollectingMethods = capabilities.ConstructedReturnsAfterCollecting,
            ConstructedRootMaps = constructedRootMaps,
            ConstructedFields = state.ConstructedFields,
            MethodDescriptors = state.MethodDescriptors,
            FieldDescriptors = state.FieldDescriptors,
            PropertyDescriptors = state.PropertyDescriptors,
            ObjectArrayDelegateAdapters = state.ObjectArrayDelegateAdapters,
            MemberExecution = state.MemberExecution,
            NamedMemberDescriptors = state.NamedMemberDescriptors,
            RequiresTypeFacts = state.RequiresTypeFacts,
            RequiresGenericArguments = state.RequiresGenericArguments,
            RequiresDeclaringTypes = state.RequiresDeclaringTypes,
            RequiresGenericDefinitions = state.RequiresGenericDefinitions,
            RequiresAssemblies = state.RequiresAssemblies,
            RequiresElementTypes = state.RequiresElementTypes,
            RequiresNullableUnderlyingTypes = state.RequiresNullableUnderlyingTypes,
            RequiresTypeAttributes = state.RequiresTypeAttributes,
            RequiresInterfaces = state.RequiresInterfaces,
            RequiresManifestResources = state.RequiresManifestResources,
            RequiresAssemblyNames = state.RequiresAssemblyNames,
            RequiresAssemblyEnumeration = state.RequiresAssemblyEnumeration,
            ConstructedStaticInitializers = [
                ..state.ConstructedStaticInitializers
                    .Order(StringComparer.Ordinal)
            ],
            DispatchCallSites = dispatchCallSites,
            SharedObjectDispatch = state.SharedObjectDispatch,
            SharedArrays = state.SharedArrays,
            TypeTestSites = typeTestSites,
            CallableMethods = state.CallableMethods,
            GeneratedCallees = state.GeneratedCallees,
            NativeCallbacks = state.NativeCallbacks,
            JSImportMethods = [.. state.JavaScriptImports.Values
                .OrderBy(method => method.JSImport!.ModuleName ?? RuntimeAbi.HostModule,
                    StringComparer.Ordinal)
                .ThenBy(method => method.JSImport!.FunctionName, StringComparer.Ordinal)],
            WitImportMethods = [.. state.WitImports.Values
                .OrderBy(method => method.WitImport!.InterfaceName, StringComparer.Ordinal)
                .ThenBy(method => method.WitImport!.FunctionName, StringComparer.Ordinal)],
            HostCallbacks = [.. state.HostCallbacks
                .OrderBy(callback => callback.ExportName, StringComparer.Ordinal)],
            JavaScriptAsyncBindings = state.JavaScriptAsyncBindings,
            JavaScriptConversions = state.JavaScriptConversions,
            ProducesJavaScriptErrors = state.ProducesJavaScriptErrors,
            ManagedCallSites = state.ManagedCallSites,
            DelegateBindings = plannedDelegateBindings,
            ManagedByRefEffects = managedByRefEffects,
            DelegateTypes = [.. state.AllocatedTypes
                .Where(delegateTypes.Recognize)
                .OrderBy(type => type.CanonicalName, StringComparer.Ordinal)],
            AllocatedTypes = [.. state.AllocatedTypes.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)],
        });
    }

    // Each site with its slot use's targets that its bound admits: one array for every site of the same slot use and
    // bound, and of the same admitted set where the receiver flow admitted it (the flow shares one set among the sites
    // its bounds admit the same receivers at).
    // Each slot use and bound's targets, and then each receiver-flow admission's, are selected side by side: one at a
    // time they took 140 s of the issue-253 three-app's O0 analysis on one thread. Selecting is a pure function of the
    // bound and the targets, and the memo is asked and told on this thread in site order, so the sites and the arrays
    // they share are what selecting in turn gives.
    private ProgramDictionary<string, DispatchCallSiteModel> DispatchCallSites(ReachabilityLedgerSnapshot state)
    {
        var uses = new Dictionary<(DispatchSlot Slot, CliTypeIdentity? Bound), int>();
        var selections = new List<(DispatchSlot Slot, CliTypeIdentity? Bound, ImmutableArray<DispatchTargetModel> SlotTargets)>();
        var admissionKeys = new Dictionary<(int Use, ImmutableHashSet<CliTypeIdentity> Admitted), int>();
        var admissions = new List<(int Use, ImmutableHashSet<CliTypeIdentity> Admitted)>();
        var sites = new List<(string Key, DispatchDeclaration Declaration, int Use, int Admission, bool Bounded)>(
            state.DispatchDeclarations.Count);
        foreach (var (key, declaration) in state.DispatchDeclarations)
        {
            var slot = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName);
            if (!uses.TryGetValue((slot, declaration.ReceiverBound), out var use))
            {
                uses.Add((slot, declaration.ReceiverBound), use = selections.Count);
                selections.Add((slot, declaration.ReceiverBound, state.DispatchTargets.GetValueOrDefault(slot, [])));
            }
            // A call dispatched by receiver flow has the targets of the receivers its flow admitted, not every target its
            // slot use has for other calls; with no bound among them, they are exactly what reached it.
            var admission = state.ReceiverFlowAdmissions.GetValueOrDefault(key);
            var admitted = -1;
            if (admission is not null && !admissionKeys.TryGetValue((use, admission.Receivers), out admitted))
            {
                admissionKeys.Add((use, admission.Receivers), admitted = admissions.Count);
                admissions.Add((use, admission.Receivers));
            }
            sites.Add((key, declaration, use, admitted, admission is { Bounded: true }));
        }

        var targets = SelectTargets(selections);
        var admittedTargets = _admittedTargets.Select(targets, admissions);
        var models = new Dictionary<string, DispatchCallSiteModel>(sites.Count, StringComparer.Ordinal);
        foreach (var (key, declaration, use, admission, bounded) in sites)
        {
            var siteTargets = admission < 0 ? targets[use] : admittedTargets[admission];
            models.Add(key, new DispatchCallSiteModel(declaration.Caller, declaration.IlOffset, declaration.Declaration,
                siteTargets)
            {
                SharesObjectDispatch = SharesObjectDispatch(declaration, siteTargets, state),
                PreciseTargets = admission >= 0 && !bounded,
                BoundedTargets = admission >= 0 && bounded,
                SlotUnimplemented = selections[use].SlotTargets.IsDefaultOrEmpty,
            });
        }
        return ProgramCollections.Adopt(models);
    }

    // Slot uses' targets as their bounds select them: the last round's selection when its list is the same, otherwise
    // selected afresh and kept. Verifying, a reused selection is selected afresh as well and must be the same.
    private ImmutableArray<DispatchTargetModel>[] SelectTargets(
        List<(DispatchSlot Slot, CliTypeIdentity? Bound, ImmutableArray<DispatchTargetModel> SlotTargets)> selections)
    {
        _selections.BeginRound();
        var reused = new ImmutableArray<DispatchTargetModel>[selections.Count];
        var reuses = new bool[selections.Count];
        for (var index = 0; index < selections.Count; index++)
        {
            var (slot, bound, slotTargets) = selections[index];
            reuses[index] = _selections.TryReuse(slot, bound, slotTargets, out reused[index]);
        }
        var targets = OrderedParallel.Map(selections.Count, index =>
            reuses[index] && !verifiesRoundReuse
                ? reused[index]
                : _siteTargets.Select(selections[index].Bound, selections[index].SlotTargets));
        for (var index = 0; index < selections.Count; index++)
        {
            var (slot, bound, slotTargets) = selections[index];
            if (!reuses[index])
            {
                _selections.Record(slot, bound, slotTargets, targets[index]);
                continue;
            }
            if (verifiesRoundReuse) DispatchTargetSelectionMemo.Confirm(slot, bound, targets[index], reused[index]);
            targets[index] = reused[index];
        }
        _selections.EndRound();
        return targets;
    }

    private static MethodRootMap EmptyRootMap(EntityKey method) => new(
        method,
        ImmutableDictionary<RootSource, int>.Empty,
        ImmutableDictionary<int, SafepointRootMap>.Empty);

    // An unbounded virtual call on object with as many targets as the preset shares at uses the shared body the
    // analysis reached for it; the shared body's own call dispatches.
    private bool SharesObjectDispatch(
        DispatchDeclaration declaration,
        ImmutableArray<DispatchTargetModel> targets,
        ReachabilityLedgerSnapshot state) =>
        declaration.Operation == CilOperation.CallVirtual &&
        declaration.ReceiverBound is null &&
        !targets.IsDefault && _objectDispatchSharing.Shares(targets.Length) &&
        state.SharedObjectDispatch.TryGetValue(declaration.Declaration.CanonicalName, out var shared) &&
        declaration.Caller != shared.CanonicalName;
}
