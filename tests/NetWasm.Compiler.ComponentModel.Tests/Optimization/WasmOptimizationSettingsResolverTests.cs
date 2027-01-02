// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Optimization;

public sealed class WasmOptimizationSettingsResolverTests
{
    private static ManagedOptimizationMode Mode(FinalWasmOptimization preset) =>
        new ManagedOptimizationModeResolver().Resolve(preset);

    // The speed levels rotate every conditional loop; the size levels only those whose condition makes no call.
    private static LoopRotationPolicy LoopRotation(FinalWasmOptimization preset) => preset switch
    {
        FinalWasmOptimization.None or FinalWasmOptimization.O0 => LoopRotationPolicy.Disabled,
        FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 => LoopRotationPolicy.Guarded,
        _ => LoopRotationPolicy.CallFree,
    };

    private static StaticInitializationHoistingPolicy StaticInitializationHoisting(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? StaticInitializationHoistingPolicy.Disabled
            : StaticInitializationHoistingPolicy.MethodEntry;

    // Every optimizing preset turns a branch whose arms only compute a number into a select.
    // Without wasm-opt, locals that never hold a value from one block into another share slots.
    private static IdleTargetPolicy IdleTargets(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? IdleTargetPolicy.SeveralCollectingTargets
            : IdleTargetPolicy.OneCollectingTarget;

    private static LocalSlotSharingPolicy LocalSlotSharing(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? LocalSlotSharingPolicy.BlockLocals
            : LocalSlotSharingPolicy.Disabled;

    private static ConditionalSelectPolicy ConditionalSelects(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? ConditionalSelectPolicy.Disabled
            : ConditionalSelectPolicy.Enabled;

    // Every optimizing preset leaves out the null checks of managed addresses it proves non-null and versions loops for
    // them.
    private static ByRefNullCheckEliminationPolicy ByRefNullChecks(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? ByRefNullCheckEliminationPolicy.Disabled
            : ByRefNullCheckEliminationPolicy.VersionedLoops;

    // Every optimizing preset copies a callee for the values its callers pass; the dev loop does not.
    private static KnownArgumentSpecializationPolicy KnownArgumentSpecialization(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? KnownArgumentSpecializationPolicy.Disabled
            : KnownArgumentSpecializationPolicy.Copies;

    // Every optimizing preset loops a static method's tail calls of itself; the dev loop keeps the calls.
    private static TailRecursionEliminationPolicy TailRecursionElimination(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? TailRecursionEliminationPolicy.Disabled
            : TailRecursionEliminationPolicy.SelfTailCalls;

    // Every optimizing preset drops values nothing reads; the dev loop computes them.
    private static DeadValueEliminationPolicy DeadValueElimination(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? DeadValueEliminationPolicy.Disabled
            : DeadValueEliminationPolicy.EffectFreeValues;

    // Every optimizing preset starts a type whose static constructor only stores constants with those values; the dev
    // loop runs the constructor and checks it.
    private static StaticPreinitializationPolicy StaticPreinitialization(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? StaticPreinitializationPolicy.Disabled
            : StaticPreinitializationPolicy.ConstantInitializers;

    // Every optimizing preset's repeated entries ask before they call the runtime; the dev loop's keep calling it, since an
    // edit replaces a method and not its entry.
    private static EntryRuntimeCallPolicy EntryRuntimeCalls(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? EntryRuntimeCallPolicy.Always
            : EntryRuntimeCallPolicy.WhenNeeded;

    // Every optimizing preset folds MathF.Sin, Cos and Tan of a constant to the C library's value; the dev loop calls them.
    private static ConstantMathFoldingPolicy ConstantMathFolding(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? ConstantMathFoldingPolicy.Disabled
            : ConstantMathFoldingPolicy.SingleTrigonometry;

    // The speed presets start an instance from a snapshot of the runtime's setup when setup is long enough to be worth it; the size presets keep the module small,
    // and the dev loop patches the module it built.
    private static StartupSnapshotPolicy StartupSnapshot(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? StartupSnapshotPolicy.WorthwhileRuntimeSetup
            : StartupSnapshotPolicy.Disabled;

    // The speed presets run a versioned loop's original in the method's loop twin; the others keep it in the function.
    private static LoopVersionPlacementPolicy LoopVersionPlacement(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? LoopVersionPlacementPolicy.MethodTwin
            : LoopVersionPlacementPolicy.InFunction;

    // Every optimizing preset inlines whole callees to replace an object by its fields: the speed ones up to 512
    // instructions of them a method, the size ones up to 256.
    private static int ObjectFusionBudget(FinalWasmOptimization preset) => preset switch
    {
        FinalWasmOptimization.None or FinalWasmOptimization.O0 => 0,
        FinalWasmOptimization.Os or FinalWasmOptimization.Oz => 256,
        _ => 512,
    };

    // A fusion may bring in twice the budget to find out what it leaves.
    private static int ObjectFusionTrialBudget(FinalWasmOptimization preset) => 2 * ObjectFusionBudget(preset);

    // None and O0 keep a state machine's tests, the size presets thread one that does not grow its method, and the speed
    // presets may grow it.
    private static int? LocalStateThreadingGrowth(FinalWasmOptimization preset) => preset switch
    {
        FinalWasmOptimization.None or FinalWasmOptimization.O0 => null,
        FinalWasmOptimization.Os or FinalWasmOptimization.Oz => 0,
        _ => 64,
    };

    // The size presets too make a fused query's states straight paths.
    private static int FusedStateThreadingGrowth(FinalWasmOptimization preset) => preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? 0 : 64;

    // Every optimizing preset tests for a class and keeps the call for the others, so the method has its loop twice.
    private static MadeObjectClassTestPolicy MadeObjectClassTests(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? MadeObjectClassTestPolicy.Disabled
            : MadeObjectClassTestPolicy.DeclaredClasses;

    // Every optimizing preset copies small finally handlers into their normal exits: the speed ones up to 256
    // instructions of copies, the size ones up to 48.
    private static int FinallyCloningBudget(FinalWasmOptimization preset) => preset switch
    {
        FinalWasmOptimization.None or FinalWasmOptimization.O0 => 0,
        FinalWasmOptimization.Os or FinalWasmOptimization.Oz => 48,
        _ => 256,
    };

    // The speed presets lay out their loops so that each back edge is the iteration's only taken jump.
    private static LoopBranchLayoutPolicy LoopBranchLayout(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? LoopBranchLayoutPolicy.FallThrough : LoopBranchLayoutPolicy.Disabled;

    // Every preset that runs wasm-opt orders commutative operands by local after it; None and O0 run no wasm-opt.
    private static CommutativeOperandOrderPolicy CommutativeOperandOrder(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? CommutativeOperandOrderPolicy.Disabled
            : CommutativeOperandOrderPolicy.ByLocal;

    // The optimizing presets hold what a loop stores in a local.
    private static LoopValueHoldingPolicy LoopValueHolding(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? LoopValueHoldingPolicy.Disabled : LoopValueHoldingPolicy.InnermostLoops;

    // Above O0, each function's failed checks branch to one throw block per exception kind; None and O0 keep the throw
    // at each check, which the early cutoff's edited bodies give as a full compile does.
    private static ImplicitThrowFoldingPolicy ImplicitThrowFolding(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? ImplicitThrowFoldingPolicy.Disabled
            : ImplicitThrowFoldingPolicy.SharedBlocks;

    // Every optimizing preset removes the loops whose work nothing reads; the dev loop does not.
    private static DeadLoopDeletionPolicy DeadLoopDeletion(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? DeadLoopDeletionPolicy.Disabled
            : DeadLoopDeletionPolicy.FiniteLoops;

    // Above O0, each await's suspension runs in a function of its own; None and O0 keep it in its method, which the
    // early cutoff's edited bodies give as a full compile does.
    private static SuspendPathOutliningPolicy SuspendPathOutlining(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? SuspendPathOutliningPolicy.Disabled
            : SuspendPathOutliningPolicy.Outlined;

    // The speed presets share CoreLib's bodies for calls on object only at large sites; the rest at 32 targets.
    private static ObjectDispatchPolicy ObjectDispatch(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? ObjectDispatchPolicy.SharedAtLargeSites
            : ObjectDispatchPolicy.Shared;

    private static SmallBlockOperationPolicy SmallBlockOperations(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? SmallBlockOperationPolicy.Inline
            : SmallBlockOperationPolicy.Bulk;

    private static DispatcherEliminationPolicy DispatcherElimination(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? DispatcherEliminationPolicy.Disabled
            : DispatcherEliminationPolicy.Reducible;

    private static EmptyFinallyRemovalPolicy EmptyFinallyRemoval(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? EmptyFinallyRemovalPolicy.Disabled
            : EmptyFinallyRemovalPolicy.EmptyHandlers;

    private static StructScalarReplacementPolicy StructScalarReplacement(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? StructScalarReplacementPolicy.Disabled
            : StructScalarReplacementPolicy.FieldAccessedLocals;

    private static AllocationScalarReplacementPolicy AllocationScalarReplacement(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? AllocationScalarReplacementPolicy.Disabled
            : AllocationScalarReplacementPolicy.NonEscapingObjects;

    private static IdempotentLoopCollapsePolicy IdempotentLoopCollapse(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? IdempotentLoopCollapsePolicy.Disabled
            : IdempotentLoopCollapsePolicy.CountedLoops;

    private static LoopStoreForwardingPolicy LoopStoreForwarding(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? LoopStoreForwardingPolicy.Disabled
            : LoopStoreForwardingPolicy.Elements;

    private static ArrayLoopIdiomPolicy ArrayLoopIdioms(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? ArrayLoopIdiomPolicy.Bulk
            : ArrayLoopIdiomPolicy.Disabled;

    // Every optimizing preset runs element-wise loops with vectors; the dev loop keeps the loop.
    private static LoopVectorizationPolicy LoopVectorization(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? LoopVectorizationPolicy.Disabled
            : LoopVectorizationPolicy.CountedLoops;

    // Every optimizing preset runs a search or a count with vectors; the dev loop keeps the loop.
    private static ConditionalLoopVectorizationPolicy ConditionalLoopVectorization(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? ConditionalLoopVectorizationPolicy.Disabled
            : ConditionalLoopVectorizationPolicy.Conditions;

    private static UntakenBranchEliminationPolicy UntakenBranchElimination(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? UntakenBranchEliminationPolicy.Disabled
            : UntakenBranchEliminationPolicy.WholeProgram;

    private static PureCallReusePolicy PureCallReuse(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? PureCallReusePolicy.Disabled
            : PureCallReusePolicy.RepeatedArguments;

    private static FieldLoadReusePolicy FieldLoadReuse(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? FieldLoadReusePolicy.Disabled
            : FieldLoadReusePolicy.AvailableLoads;

    private static ConditionalStoreMergingPolicy ConditionalStoreMerging(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? ConditionalStoreMergingPolicy.Disabled
            : ConditionalStoreMergingPolicy.SameFieldArms;

    private static InlineArrayDataPolicy InlineArrayData(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? InlineArrayDataPolicy.Disabled
            : InlineArrayDataPolicy.Inline;

    private static QuotientReusePolicy QuotientReuse(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? QuotientReusePolicy.Disabled
            : QuotientReusePolicy.AvailableQuotients;

    private static IntegerCheckEliminationPolicy IntegerCheckElimination(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? IntegerCheckEliminationPolicy.Disabled
            : IntegerCheckEliminationPolicy.ProvenRanges;

    private static NewObjectNullCheckEliminationPolicy NewObjectNullCheckElimination(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? NewObjectNullCheckEliminationPolicy.Disabled
            : NewObjectNullCheckEliminationPolicy.ConstructedObjects;

    private static MulticastDispatchPolicy MulticastDispatch(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
            ? MulticastDispatchPolicy.Inline
            : MulticastDispatchPolicy.Shared;

    private static LoopStrengthReductionPolicy LoopStrengthReduction(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? LoopStrengthReductionPolicy.Disabled
            : LoopStrengthReductionPolicy.AddressInduction;

    private static RangeBranchFoldingPolicy RangeBranchFolding(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? RangeBranchFoldingPolicy.Disabled
            : RangeBranchFoldingPolicy.ProvenRanges;

    // The presets that take whole-program facts take which runtime-async methods cannot suspend.
    private static RuntimeAsyncSuspensionPolicy RuntimeAsyncSuspension(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? RuntimeAsyncSuspensionPolicy.Local
            : RuntimeAsyncSuspensionPolicy.WholeProgram;

    // An open program (a hot-reload build's) dispatches by declared type: what an edit hands on then moves no call's targets.
    [Fact]
    public void AnOpenProgramDispatchesNoCallByReceiverFlow() =>
        Assert.Equal(ReceiverFlowDispatchPolicy.NoCall, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())
            .Resolve(FinalWasmOptimization.O0, new() { ProgramTypes = ProgramTypesPolicy.Open }).ReceiverFlowDispatch);

    // The type an edit adds may be the one that brings object's calls to a threshold, which must not rewrite them all.
    [Fact]
    public void AnOpenProgramSharesObjectDispatchAtAnyTargetCount() =>
        Assert.Equal(ObjectDispatchPolicy.AlwaysShared, new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())
            .Resolve(FinalWasmOptimization.O0, new() { ProgramTypes = ProgramTypesPolicy.Open }).ObjectDispatch);

    // Every preset dispatches every virtual call by receiver flow, so every level reaches the same host imports; the
    // early cutoff serves an edit at None and O0 when the edited methods give the flow what they gave before.
    private static ReceiverFlowDispatchPolicy ReceiverFlowDispatch(FinalWasmOptimization preset) =>
        ReceiverFlowDispatchPolicy.EveryVirtualCall;

    // At every level: the fold decides which host imports a program reaches, which no level may change.
    private static UnwrittenStaticFieldFoldingPolicy UnwrittenStaticFieldFolding(FinalWasmOptimization preset) =>
        UnwrittenStaticFieldFoldingPolicy.WholeProgram;

    private static LoopInvariantExpressionHoistingPolicy LoopInvariantExpressionHoisting(FinalWasmOptimization preset) =>
        preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
            ? LoopInvariantExpressionHoistingPolicy.Disabled
            : LoopInvariantExpressionHoistingPolicy.BranchingExpressions;

    private static bool WholeProgramDefault(FinalWasmOptimization preset) => preset switch
    {
        FinalWasmOptimization.None or FinalWasmOptimization.O0 => false,
        FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 or FinalWasmOptimization.Os or FinalWasmOptimization.Oz => true,
        _ => throw new ArgumentOutOfRangeException(nameof(preset)),
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WholeProgramOverridesAreIndependentOfEachOtherAndThePreset(bool enabled)
    {
        var resolver = Create();
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>().Where(value => value != FinalWasmOptimization.None))
        {
            var baseline = resolver.Resolve(preset);
            var constants = resolver.Resolve(preset, new(ConstantArgumentPropagation: enabled
                ? ManagedConstantArgumentPropagation.Enabled : ManagedConstantArgumentPropagation.Disabled));
            var population = resolver.Resolve(preset, new(StaticArrayPopulationElimination: enabled
                ? ManagedStaticArrayPopulationElimination.Enabled : ManagedStaticArrayPopulationElimination.Disabled));
            var calls = resolver.Resolve(preset, new(ConstantCallFolding: enabled
                ? ManagedConstantCallFolding.Enabled : ManagedConstantCallFolding.Disabled));
            var bitTests = resolver.Resolve(preset, new(SwitchBitTests: enabled
                ? ManagedSwitchBitTests.Enabled : ManagedSwitchBitTests.Disabled));
            var selects = resolver.Resolve(preset, new(ConditionalSelects: enabled
                ? ManagedConditionalSelects.Enabled : ManagedConditionalSelects.Disabled));
            var byRefNullChecks = resolver.Resolve(preset, new(ByRefNullCheckElimination: enabled
                ? ManagedByRefNullCheckElimination.Enabled : ManagedByRefNullCheckElimination.Disabled));
            var devirtualization = resolver.Resolve(preset, new(Devirtualization: enabled
                ? ManagedDevirtualization.Enabled : ManagedDevirtualization.Disabled));
            var knownArguments = resolver.Resolve(preset, new(KnownArgumentSpecialization: enabled
                ? ManagedKnownArgumentSpecialization.Enabled : ManagedKnownArgumentSpecialization.Disabled));
            var deadLoops = resolver.Resolve(preset, new(DeadLoopDeletion: enabled
                ? ManagedDeadLoopDeletion.Enabled : ManagedDeadLoopDeletion.Disabled));
            var tailRecursion = resolver.Resolve(preset, new(TailRecursionElimination: enabled
                ? ManagedTailRecursionElimination.Enabled : ManagedTailRecursionElimination.Disabled));
            var deadValues = resolver.Resolve(preset, new(DeadValueElimination: enabled
                ? ManagedDeadValueElimination.Enabled : ManagedDeadValueElimination.Disabled));
            var preinitialization = resolver.Resolve(preset, new(StaticPreinitialization: enabled
                ? ManagedStaticPreinitialization.Enabled : ManagedStaticPreinitialization.Disabled));
            var protectedMethods = resolver.Resolve(preset, new(InlineProtectedMethods: enabled));
            var constantMath = resolver.Resolve(preset, new(ConstantMathFolding: enabled
                ? ManagedConstantMathFolding.Enabled : ManagedConstantMathFolding.Disabled));
            var snapshot = resolver.Resolve(preset, new(StartupSnapshot: !enabled
                ? ManagedStartupSnapshot.Disabled
                // The dev loop refuses one (TheDevLoopRefusesAStartupSnapshot).
                : preset == FinalWasmOptimization.O0 ? ManagedStartupSnapshot.Auto : ManagedStartupSnapshot.Enabled));
            var allocations = resolver.Resolve(preset, new(AllocationElimination: enabled
                ? ManagedAllocationElimination.Enabled : ManagedAllocationElimination.Disabled));
            var rotation = resolver.Resolve(preset, new(LoopRotation: enabled
                ? ManagedLoopRotation.Enabled : ManagedLoopRotation.Disabled));
            var storeChecks = resolver.Resolve(preset, new(ArrayStoreCheckElimination: enabled
                ? ManagedArrayStoreCheckElimination.Enabled : ManagedArrayStoreCheckElimination.Disabled));
            var dispatchers = resolver.Resolve(preset, new(DispatcherElimination: enabled
                ? ManagedDispatcherElimination.Enabled : ManagedDispatcherElimination.Disabled));
            var emptyFinallys = resolver.Resolve(preset, new(EmptyFinallyRemoval: enabled
                ? ManagedEmptyFinallyRemoval.Enabled : ManagedEmptyFinallyRemoval.Disabled));
            var structs = resolver.Resolve(preset, new(StructScalarReplacement: enabled
                ? ManagedStructScalarReplacement.Enabled : ManagedStructScalarReplacement.Disabled));
            var allocationScalars = resolver.Resolve(preset, new(AllocationScalarReplacement: enabled
                ? ManagedAllocationScalarReplacement.Enabled : ManagedAllocationScalarReplacement.Disabled));
            var idempotentLoops = resolver.Resolve(preset, new(IdempotentLoopCollapse: enabled
                ? ManagedIdempotentLoopCollapse.Enabled : ManagedIdempotentLoopCollapse.Disabled));
            var loopStores = resolver.Resolve(preset, new(LoopStoreForwarding: enabled
                ? ManagedLoopStoreForwarding.Enabled : ManagedLoopStoreForwarding.Disabled));
            var arrayLoops = resolver.Resolve(preset, new(ArrayLoopIdioms: enabled
                ? ManagedArrayLoopIdioms.Enabled : ManagedArrayLoopIdioms.Disabled));
            var vectorization = resolver.Resolve(preset, new(LoopVectorization: enabled
                ? ManagedLoopVectorization.Enabled : ManagedLoopVectorization.Disabled));
            var conditionalLoops = resolver.Resolve(preset, new(ConditionalLoopVectorization: enabled
                ? ManagedConditionalLoopVectorization.Enabled : ManagedConditionalLoopVectorization.Disabled));
            var untakenBranches = resolver.Resolve(preset, new(UntakenBranchElimination: !enabled
                ? ManagedUntakenBranchElimination.Disabled
                // The dev loop refuses it (TheDevLoopRefusesUntakenBranchElimination).
                : preset == FinalWasmOptimization.O0 ? ManagedUntakenBranchElimination.Auto : ManagedUntakenBranchElimination.Enabled));
            var pureCalls = resolver.Resolve(preset, new(PureCallReuse: enabled
                ? ManagedPureCallReuse.Enabled : ManagedPureCallReuse.Disabled));
            var fieldLoads = resolver.Resolve(preset, new(FieldLoadReuse: enabled
                ? ManagedFieldLoadReuse.Enabled : ManagedFieldLoadReuse.Disabled));
            var storeMerging = resolver.Resolve(preset, new(ConditionalStoreMerging: enabled
                ? ManagedConditionalStoreMerging.Enabled : ManagedConditionalStoreMerging.Disabled));
            var arrayData = resolver.Resolve(preset, new(InlineArrayData: enabled
                ? ManagedInlineArrayData.Enabled : ManagedInlineArrayData.Disabled));
            var quotients = resolver.Resolve(preset, new(QuotientReuse: enabled
                ? ManagedQuotientReuse.Enabled : ManagedQuotientReuse.Disabled));
            var integerChecks = resolver.Resolve(preset, new(IntegerCheckElimination: enabled
                ? ManagedIntegerCheckElimination.Enabled : ManagedIntegerCheckElimination.Disabled));
            var invariantExpressions = resolver.Resolve(preset, new(LoopInvariantExpressionHoisting: enabled
                ? ManagedLoopInvariantExpressionHoisting.Enabled : ManagedLoopInvariantExpressionHoisting.Disabled));
            var multicast = resolver.Resolve(preset, new(MulticastInlineDispatch: enabled
                ? ManagedMulticastInlineDispatch.Enabled : ManagedMulticastInlineDispatch.Disabled));
            var newObjects = resolver.Resolve(preset, new(NewObjectNullCheckElimination: enabled
                ? ManagedNewObjectNullCheckElimination.Enabled : ManagedNewObjectNullCheckElimination.Disabled));
            var strengthReduction = resolver.Resolve(preset, new(LoopStrengthReduction: enabled
                ? ManagedLoopStrengthReduction.Enabled : ManagedLoopStrengthReduction.Disabled));
            var rangeBranches = resolver.Resolve(preset, new(RangeBranchFolding: enabled
                ? ManagedRangeBranchFolding.Enabled : ManagedRangeBranchFolding.Disabled));
            var unwrittenStaticFields = resolver.Resolve(preset, new(UnwrittenStaticFieldFolding: enabled
                ? ManagedUnwrittenStaticFieldFolding.Enabled : ManagedUnwrittenStaticFieldFolding.Disabled));
            Assert.Equal(baseline with
            {
                ConstantArgumentPropagation = enabled ? ConstantArgumentPropagationPolicy.Conservative : ConstantArgumentPropagationPolicy.Disabled,
            }, constants);
            Assert.Equal(baseline with
            {
                StaticArrayPopulationElimination = enabled ? StaticArrayPopulationEliminationPolicy.Conservative : StaticArrayPopulationEliminationPolicy.Disabled,
            }, population);
            Assert.Equal(baseline with
            {
                ConstantCallFolding = enabled ? ConstantCallFoldingPolicy.Conservative : ConstantCallFoldingPolicy.Disabled,
            }, calls);
            Assert.Equal(baseline with
            {
                SwitchBitTests = enabled ? SwitchBitTestPolicy.Conservative : SwitchBitTestPolicy.Disabled,
            }, bitTests);
            Assert.Equal(baseline with
            {
                ConditionalSelects = enabled ? ConditionalSelectPolicy.Enabled : ConditionalSelectPolicy.Disabled,
            }, selects);
            Assert.Equal(baseline with
            {
                ByRefNullCheckElimination = enabled
                    ? ByRefNullCheckEliminationPolicy.VersionedLoops : ByRefNullCheckEliminationPolicy.Disabled,
                LoopVersionPlacement = enabled ? LoopVersionPlacement(preset) : LoopVersionPlacementPolicy.InFunction,
            }, byRefNullChecks);
            Assert.Equal(baseline with
            {
                Devirtualization = enabled ? DevirtualizationPolicy.ExactType : DevirtualizationPolicy.Disabled,
            }, devirtualization);
            Assert.Equal(baseline with
            {
                KnownArgumentSpecialization = enabled
                    ? KnownArgumentSpecializationPolicy.Copies : KnownArgumentSpecializationPolicy.Disabled,
            }, knownArguments);
            Assert.Equal(baseline with
            {
                DeadLoopDeletion = enabled ? DeadLoopDeletionPolicy.FiniteLoops : DeadLoopDeletionPolicy.Disabled,
            }, deadLoops);
            Assert.Equal(baseline with
            {
                TailRecursionElimination = enabled
                    ? TailRecursionEliminationPolicy.SelfTailCalls : TailRecursionEliminationPolicy.Disabled,
            }, tailRecursion);
            Assert.Equal(baseline with
            {
                DeadValueElimination = enabled
                    ? DeadValueEliminationPolicy.EffectFreeValues : DeadValueEliminationPolicy.Disabled,
            }, deadValues);
            Assert.Equal(baseline with
            {
                StaticPreinitialization = enabled
                    ? StaticPreinitializationPolicy.ConstantInitializers : StaticPreinitializationPolicy.Disabled,
            }, preinitialization);
            Assert.Equal(baseline with
            {
                ProtectedMethodInlining = enabled
                    ? ProtectedMethodInliningPolicy.Enabled : ProtectedMethodInliningPolicy.Disabled,
            }, protectedMethods);
            Assert.Equal(baseline with
            {
                ConstantMathFolding = enabled ? ConstantMathFoldingPolicy.SingleTrigonometry : ConstantMathFoldingPolicy.Disabled,
            }, constantMath);
            Assert.Equal(baseline with
            {
                StartupSnapshot = enabled && preset != FinalWasmOptimization.O0 ? StartupSnapshotPolicy.RuntimeSetup : StartupSnapshotPolicy.Disabled,
            }, snapshot);
            Assert.Equal(baseline with
            {
                AllocationElimination = enabled ? AllocationEliminationPolicy.Unused : AllocationEliminationPolicy.Disabled,
            }, allocations);
            Assert.Equal(baseline with
            {
                LoopRotation = enabled ? LoopRotationPolicy.Guarded : LoopRotationPolicy.Disabled,
            }, rotation);
            Assert.Equal(baseline with
            {
                ArrayStoreCheckElimination = enabled
                    ? ArrayStoreCheckEliminationPolicy.ExactElementTypes : ArrayStoreCheckEliminationPolicy.Disabled,
            }, storeChecks);
            Assert.Equal(baseline with
            {
                DispatcherElimination = enabled
                    ? DispatcherEliminationPolicy.Reducible : DispatcherEliminationPolicy.Disabled,
            }, dispatchers);
            Assert.Equal(baseline with
            {
                EmptyFinallyRemoval = enabled
                    ? EmptyFinallyRemovalPolicy.EmptyHandlers : EmptyFinallyRemovalPolicy.Disabled,
            }, emptyFinallys);
            Assert.Equal(baseline with
            {
                StructScalarReplacement = enabled
                    ? StructScalarReplacementPolicy.FieldAccessedLocals : StructScalarReplacementPolicy.Disabled,
            }, structs);
            Assert.Equal(baseline with
            {
                AllocationScalarReplacement = enabled
                    ? AllocationScalarReplacementPolicy.NonEscapingObjects : AllocationScalarReplacementPolicy.Disabled,
            }, allocationScalars);
            Assert.Equal(baseline with
            {
                IdempotentLoopCollapse = enabled
                    ? IdempotentLoopCollapsePolicy.CountedLoops : IdempotentLoopCollapsePolicy.Disabled,
            }, idempotentLoops);
            Assert.Equal(baseline with
            {
                LoopStoreForwarding = enabled
                    ? LoopStoreForwardingPolicy.Elements : LoopStoreForwardingPolicy.Disabled,
            }, loopStores);
            Assert.Equal(baseline with
            {
                ArrayLoopIdioms = enabled
                    ? ArrayLoopIdiomPolicy.Bulk : ArrayLoopIdiomPolicy.Disabled,
            }, arrayLoops);
            Assert.Equal(baseline with
            {
                LoopVectorization = enabled
                    ? LoopVectorizationPolicy.CountedLoops : LoopVectorizationPolicy.Disabled,
            }, vectorization);
            Assert.Equal(baseline with
            {
                ConditionalLoopVectorization = enabled
                    ? ConditionalLoopVectorizationPolicy.Conditions : ConditionalLoopVectorizationPolicy.Disabled,
            }, conditionalLoops);
            Assert.Equal(baseline with
            {
                UntakenBranchElimination = enabled && preset != FinalWasmOptimization.O0
                    ? UntakenBranchEliminationPolicy.WholeProgram : UntakenBranchEliminationPolicy.Disabled,
            }, untakenBranches);
            Assert.Equal(baseline with
            {
                PureCallReuse = enabled
                    ? PureCallReusePolicy.RepeatedArguments : PureCallReusePolicy.Disabled,
            }, pureCalls);
            Assert.Equal(baseline with
            {
                FieldLoadReuse = enabled
                    ? FieldLoadReusePolicy.AvailableLoads : FieldLoadReusePolicy.Disabled,
            }, fieldLoads);
            Assert.Equal(baseline with
            {
                ConditionalStoreMerging = enabled
                    ? ConditionalStoreMergingPolicy.SameFieldArms : ConditionalStoreMergingPolicy.Disabled,
            }, storeMerging);
            Assert.Equal(baseline with
            {
                InlineArrayData = enabled
                    ? InlineArrayDataPolicy.Inline : InlineArrayDataPolicy.Disabled,
            }, arrayData);
            Assert.Equal(baseline with
            {
                QuotientReuse = enabled
                    ? QuotientReusePolicy.AvailableQuotients : QuotientReusePolicy.Disabled,
            }, quotients);
            Assert.Equal(baseline with
            {
                IntegerCheckElimination = enabled
                    ? IntegerCheckEliminationPolicy.ProvenRanges : IntegerCheckEliminationPolicy.Disabled,
            }, integerChecks);
            Assert.Equal(baseline with
            {
                LoopInvariantExpressionHoisting = enabled
                    ? LoopInvariantExpressionHoistingPolicy.BranchingExpressions : LoopInvariantExpressionHoistingPolicy.Disabled,
            }, invariantExpressions);
            Assert.Equal(baseline with
            {
                MulticastDispatch = enabled ? MulticastDispatchPolicy.Inline : MulticastDispatchPolicy.Shared,
            }, multicast);
            Assert.Equal(baseline with
            {
                NewObjectNullCheckElimination = enabled
                    ? NewObjectNullCheckEliminationPolicy.ConstructedObjects : NewObjectNullCheckEliminationPolicy.Disabled,
            }, newObjects);
            Assert.Equal(baseline with
            {
                LoopStrengthReduction = enabled
                    ? LoopStrengthReductionPolicy.AddressInduction : LoopStrengthReductionPolicy.Disabled,
            }, strengthReduction);
            Assert.Equal(baseline with
            {
                RangeBranchFolding = enabled ? RangeBranchFoldingPolicy.ProvenRanges : RangeBranchFoldingPolicy.Disabled,
            }, rangeBranches);
            Assert.Equal(baseline with
            {
                UnwrittenStaticFieldFolding = enabled
                    ? UnwrittenStaticFieldFoldingPolicy.WholeProgram : UnwrittenStaticFieldFoldingPolicy.Disabled,
            }, unwrittenStaticFields);
        }
    }

    [Fact]
    public void WholeProgramOverridesRejectInvalidValuesAndEnabledNone()
    {
        var resolver = Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ConstantArgumentPropagation: (ManagedConstantArgumentPropagation)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(StaticArrayPopulationElimination: (ManagedStaticArrayPopulationElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ConstantCallFolding: (ManagedConstantCallFolding)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(SwitchBitTests: (ManagedSwitchBitTests)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ConditionalSelects: (ManagedConditionalSelects)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ByRefNullCheckElimination: (ManagedByRefNullCheckElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(KnownArgumentSpecialization: (ManagedKnownArgumentSpecialization)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(DeadLoopDeletion: (ManagedDeadLoopDeletion)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(TailRecursionElimination: (ManagedTailRecursionElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(DeadValueElimination: (ManagedDeadValueElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(StaticPreinitialization: (ManagedStaticPreinitialization)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ConstantMathFolding: (ManagedConstantMathFolding)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(StartupSnapshot: (ManagedStartupSnapshot)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(CheckedMode: (ManagedCheckedMode)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(Devirtualization: (ManagedDevirtualization)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(AllocationElimination: (ManagedAllocationElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(LoopRotation: (ManagedLoopRotation)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ArrayStoreCheckElimination: (ManagedArrayStoreCheckElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(DispatcherElimination: (ManagedDispatcherElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(EmptyFinallyRemoval: (ManagedEmptyFinallyRemoval)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(StructScalarReplacement: (ManagedStructScalarReplacement)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(AllocationScalarReplacement: (ManagedAllocationScalarReplacement)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(IdempotentLoopCollapse: (ManagedIdempotentLoopCollapse)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(LoopStoreForwarding: (ManagedLoopStoreForwarding)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ArrayLoopIdioms: (ManagedArrayLoopIdioms)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(LoopVectorization: (ManagedLoopVectorization)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ConditionalLoopVectorization: (ManagedConditionalLoopVectorization)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(UntakenBranchElimination: (ManagedUntakenBranchElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(PureCallReuse: (ManagedPureCallReuse)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(FieldLoadReuse: (ManagedFieldLoadReuse)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(ConditionalStoreMerging: (ManagedConditionalStoreMerging)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(InlineArrayData: (ManagedInlineArrayData)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(QuotientReuse: (ManagedQuotientReuse)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(IntegerCheckElimination: (ManagedIntegerCheckElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(LoopInvariantExpressionHoisting: (ManagedLoopInvariantExpressionHoisting)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(MulticastInlineDispatch: (ManagedMulticastInlineDispatch)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(NewObjectNullCheckElimination: (ManagedNewObjectNullCheckElimination)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(LoopStrengthReduction: (ManagedLoopStrengthReduction)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(RangeBranchFolding: (ManagedRangeBranchFolding)255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resolver.Resolve(FinalWasmOptimization.Oz,
            new(UnwrittenStaticFieldFolding: (ManagedUnwrittenStaticFieldFolding)255)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ConstantArgumentPropagation: ManagedConstantArgumentPropagation.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(StaticArrayPopulationElimination: ManagedStaticArrayPopulationElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ConstantCallFolding: ManagedConstantCallFolding.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(SwitchBitTests: ManagedSwitchBitTests.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(Devirtualization: ManagedDevirtualization.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(KnownArgumentSpecialization: ManagedKnownArgumentSpecialization.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(DeadLoopDeletion: ManagedDeadLoopDeletion.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(TailRecursionElimination: ManagedTailRecursionElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(DeadValueElimination: ManagedDeadValueElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(StaticPreinitialization: ManagedStaticPreinitialization.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ConstantMathFolding: ManagedConstantMathFolding.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(AllocationElimination: ManagedAllocationElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(LoopRotation: ManagedLoopRotation.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ArrayStoreCheckElimination: ManagedArrayStoreCheckElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(DispatcherElimination: ManagedDispatcherElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(EmptyFinallyRemoval: ManagedEmptyFinallyRemoval.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(StructScalarReplacement: ManagedStructScalarReplacement.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(AllocationScalarReplacement: ManagedAllocationScalarReplacement.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(IdempotentLoopCollapse: ManagedIdempotentLoopCollapse.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(LoopStoreForwarding: ManagedLoopStoreForwarding.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ArrayLoopIdioms: ManagedArrayLoopIdioms.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(LoopVectorization: ManagedLoopVectorization.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ConditionalLoopVectorization: ManagedConditionalLoopVectorization.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(PureCallReuse: ManagedPureCallReuse.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(FieldLoadReuse: ManagedFieldLoadReuse.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(ConditionalStoreMerging: ManagedConditionalStoreMerging.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(InlineArrayData: ManagedInlineArrayData.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(QuotientReuse: ManagedQuotientReuse.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(IntegerCheckElimination: ManagedIntegerCheckElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(LoopInvariantExpressionHoisting: ManagedLoopInvariantExpressionHoisting.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(MulticastInlineDispatch: ManagedMulticastInlineDispatch.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(NewObjectNullCheckElimination: ManagedNewObjectNullCheckElimination.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(LoopStrengthReduction: ManagedLoopStrengthReduction.Enabled)));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(RangeBranchFolding: ManagedRangeBranchFolding.Enabled)));
        // The unwritten-field fold runs at every level, None included, so enabling it there is its default.
        Assert.Equal(UnwrittenStaticFieldFoldingPolicy.WholeProgram, resolver.Resolve(FinalWasmOptimization.None,
            new(UnwrittenStaticFieldFolding: ManagedUnwrittenStaticFieldFolding.Enabled)).UnwrittenStaticFieldFolding);
        Assert.Throws<ArgumentException>(() => resolver.Resolve(FinalWasmOptimization.None,
            new(LoopInvariantFieldHoisting: ManagedLoopInvariantFieldHoisting.NullChecks)));
        Assert.Equal(resolver.Resolve(FinalWasmOptimization.None), resolver.Resolve(FinalWasmOptimization.None,
            new(ConstantArgumentPropagation: ManagedConstantArgumentPropagation.Disabled,
                StaticArrayPopulationElimination: ManagedStaticArrayPopulationElimination.Disabled,
                ConstantCallFolding: ManagedConstantCallFolding.Disabled,
                SwitchBitTests: ManagedSwitchBitTests.Disabled,
                Devirtualization: ManagedDevirtualization.Disabled,
                AllocationElimination: ManagedAllocationElimination.Disabled,
                LoopRotation: ManagedLoopRotation.Disabled,
                ArrayStoreCheckElimination: ManagedArrayStoreCheckElimination.Disabled,
                DispatcherElimination: ManagedDispatcherElimination.Disabled,
                EmptyFinallyRemoval: ManagedEmptyFinallyRemoval.Disabled,
                StructScalarReplacement: ManagedStructScalarReplacement.Disabled,
                AllocationScalarReplacement: ManagedAllocationScalarReplacement.Disabled,
                IdempotentLoopCollapse: ManagedIdempotentLoopCollapse.Disabled,
                LoopStoreForwarding: ManagedLoopStoreForwarding.Disabled,
                ArrayLoopIdioms: ManagedArrayLoopIdioms.Disabled,
                LoopVectorization: ManagedLoopVectorization.Disabled,
                ConditionalLoopVectorization: ManagedConditionalLoopVectorization.Disabled,
                UntakenBranchElimination: ManagedUntakenBranchElimination.Disabled,
                PureCallReuse: ManagedPureCallReuse.Disabled,
                FieldLoadReuse: ManagedFieldLoadReuse.Disabled,
                ConditionalStoreMerging: ManagedConditionalStoreMerging.Disabled,
                InlineArrayData: ManagedInlineArrayData.Disabled,
                QuotientReuse: ManagedQuotientReuse.Disabled,
                IntegerCheckElimination: ManagedIntegerCheckElimination.Disabled,
                LoopInvariantExpressionHoisting: ManagedLoopInvariantExpressionHoisting.Disabled,
                MulticastInlineDispatch: ManagedMulticastInlineDispatch.Disabled,
                NewObjectNullCheckElimination: ManagedNewObjectNullCheckElimination.Disabled,
                LoopStrengthReduction: ManagedLoopStrengthReduction.Disabled,
                RangeBranchFolding: ManagedRangeBranchFolding.Disabled,
                // The unwritten-field fold is None's default too.
                UnwrittenStaticFieldFolding: ManagedUnwrittenStaticFieldFolding.Enabled)));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmInlineAnnotationSelection.Remove,
        LoopInvariantFieldHoistingPolicy.Disabled, StaticDataViewEliminationPolicy.Disabled,
        AddressTakenValuePromotionPolicy.Disabled, ManagedMethodInliningPolicy.Disabled,
        BranchPrefixDuplicationPolicy.Disabled)]
    [InlineData(FinalWasmOptimization.O0, WasmInlineAnnotationSelection.Remove,
        LoopInvariantFieldHoistingPolicy.Disabled, StaticDataViewEliminationPolicy.Disabled,
        AddressTakenValuePromotionPolicy.Disabled, ManagedMethodInliningPolicy.Disabled,
        BranchPrefixDuplicationPolicy.Disabled)]
    [InlineData(FinalWasmOptimization.O1, WasmInlineAnnotationSelection.Preserve,
        LoopInvariantFieldHoistingPolicy.NullChecks, StaticDataViewEliminationPolicy.Conservative,
        AddressTakenValuePromotionPolicy.References, ManagedMethodInliningPolicy.Speed,
        BranchPrefixDuplicationPolicy.Speed)]
    [InlineData(FinalWasmOptimization.O2, WasmInlineAnnotationSelection.Preserve,
        LoopInvariantFieldHoistingPolicy.NullChecks, StaticDataViewEliminationPolicy.Conservative,
        AddressTakenValuePromotionPolicy.References, ManagedMethodInliningPolicy.Speed,
        BranchPrefixDuplicationPolicy.Speed)]
    [InlineData(FinalWasmOptimization.O3, WasmInlineAnnotationSelection.Preserve,
        LoopInvariantFieldHoistingPolicy.NullChecks, StaticDataViewEliminationPolicy.Conservative,
        AddressTakenValuePromotionPolicy.References, ManagedMethodInliningPolicy.Speed,
        BranchPrefixDuplicationPolicy.Speed)]
    [InlineData(FinalWasmOptimization.Os, WasmInlineAnnotationSelection.SizeAware,
        LoopInvariantFieldHoistingPolicy.NullChecks, StaticDataViewEliminationPolicy.Conservative,
        AddressTakenValuePromotionPolicy.References, ManagedMethodInliningPolicy.Loops,
        BranchPrefixDuplicationPolicy.SizeAware)]
    [InlineData(FinalWasmOptimization.Oz, WasmInlineAnnotationSelection.SizeAware,
        LoopInvariantFieldHoistingPolicy.NullChecks, StaticDataViewEliminationPolicy.Conservative,
        AddressTakenValuePromotionPolicy.References, ManagedMethodInliningPolicy.Loops,
        BranchPrefixDuplicationPolicy.SizeAware)]
    public void PreservesPresetDefaults(
        FinalWasmOptimization preset,
        WasmInlineAnnotationSelection selection,
        LoopInvariantFieldHoistingPolicy fieldHoisting,
        StaticDataViewEliminationPolicy staticDataViews,
        AddressTakenValuePromotionPolicy valuePromotion,
        ManagedMethodInliningPolicy methodInlining,
        BranchPrefixDuplicationPolicy branchPrefixDuplication)
    {
        var resolver = Create();
        // Managed AggressiveInlining hints also survive at the size levels; the runtime's follow the preset.
        var managedSelection = preset is FinalWasmOptimization.Os or FinalWasmOptimization.Oz
            ? WasmInlineAnnotationSelection.Preserve : selection;
        var expected = new WasmOptimizationSettings(
            preset,
            Mode(preset),
            managedSelection,
            selection,
            fieldHoisting,
            staticDataViews,
            valuePromotion,
            methodInlining,
            branchPrefixDuplication,
            preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
                ? ScalarCallPreservationPolicy.Conservative
                : preset is FinalWasmOptimization.Os or FinalWasmOptimization.Oz
                    ? ScalarCallPreservationPolicy.FloatingPoint
                    : ScalarCallPreservationPolicy.Disabled,
            preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
                ? ArrayBoundsCheckEliminationPolicy.Disabled
                : ArrayBoundsCheckEliminationPolicy.Conservative,
            preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 ? LoopUnrollingPolicy.Bounded : LoopUnrollingPolicy.Disabled,
            WholeProgramDefault(preset) ? ConstantArgumentPropagationPolicy.Conservative : ConstantArgumentPropagationPolicy.Disabled,
            WholeProgramDefault(preset) ? StaticArrayPopulationEliminationPolicy.Conservative : StaticArrayPopulationEliminationPolicy.Disabled,
            WholeProgramDefault(preset) ? ConstantCallFoldingPolicy.Conservative : ConstantCallFoldingPolicy.Disabled,
            preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? SwitchBitTestPolicy.Disabled : SwitchBitTestPolicy.Conservative,
            preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? DevirtualizationPolicy.Disabled : DevirtualizationPolicy.ExactType,
            preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? AllocationEliminationPolicy.Disabled : AllocationEliminationPolicy.Unused,
            LoopRotation(preset),
            preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
                ? ArrayStoreCheckEliminationPolicy.Disabled : ArrayStoreCheckEliminationPolicy.ExactElementTypes,
            StaticInitializationHoisting(preset),
            SmallBlockOperations(preset),
            DispatcherElimination(preset),
            EmptyFinallyRemoval(preset),
            StructScalarReplacement(preset),
            AllocationScalarReplacement(preset),
            IdempotentLoopCollapse(preset),
            LoopStoreForwarding(preset),
            ArrayLoopIdioms(preset),
            LoopVectorization(preset),
            PureCallReuse(preset),
            FieldLoadReuse(preset),
            ConditionalStoreMerging(preset),
            InlineArrayData(preset),
            QuotientReuse(preset),
            IntegerCheckElimination(preset),
            LoopInvariantExpressionHoisting: LoopInvariantExpressionHoisting(preset),
            MulticastDispatch: MulticastDispatch(preset),
            NewObjectNullCheckElimination: NewObjectNullCheckElimination(preset),
            LoopStrengthReduction: LoopStrengthReduction(preset),
            RangeBranchFolding: RangeBranchFolding(preset),
            UnwrittenStaticFieldFolding: UnwrittenStaticFieldFolding(preset),
            ObjectDispatch: ObjectDispatch(preset),
            ConditionalSelects: ConditionalSelects(preset),
            LocalSlotSharing: LocalSlotSharing(preset),
            IdleTargets: IdleTargets(preset),
            RuntimeAsyncSuspension: RuntimeAsyncSuspension(preset),
            ByRefNullCheckElimination: ByRefNullChecks(preset),
            FinallyCloningBudget: FinallyCloningBudget(preset),
            ObjectFusionBudget: ObjectFusionBudget(preset),
            ObjectFusionTrialBudget: ObjectFusionTrialBudget(preset),
            LocalStateThreadingGrowth: LocalStateThreadingGrowth(preset),
            FusedStateThreadingGrowth: FusedStateThreadingGrowth(preset),
            MadeObjectClassTests: MadeObjectClassTests(preset),
            ReceiverFlowDispatch: ReceiverFlowDispatch(preset),
            LoopVersionPlacement: LoopVersionPlacement(preset),
            KnownArgumentSpecialization: KnownArgumentSpecialization(preset),
            MergeSimilarFunctions: preset is FinalWasmOptimization.Os or FinalWasmOptimization.Oz,
            LoopBranchLayout: LoopBranchLayout(preset),
            CommutativeOperandOrder: CommutativeOperandOrder(preset),
            LoopValueHolding: LoopValueHolding(preset),
            ImplicitThrowFolding: ImplicitThrowFolding(preset),
            SuspendPathOutlining: SuspendPathOutlining(preset),
            DeadLoopDeletion: DeadLoopDeletion(preset),
            TailRecursionElimination: TailRecursionElimination(preset),
            DeadValueElimination: DeadValueElimination(preset),
            StaticPreinitialization: StaticPreinitialization(preset),
            ConstantMathFolding: ConstantMathFolding(preset),
            StartupSnapshot: StartupSnapshot(preset),
            EntryRuntimeCalls: EntryRuntimeCalls(preset),
            ConditionalLoopVectorization: ConditionalLoopVectorization(preset),
            UntakenBranchElimination: UntakenBranchElimination(preset));
        var actual = resolver.Resolve(preset);
        Assert.Equal(expected, actual);
        Assert.Equal(preset, actual.BackendPreset);
        Assert.Equal(managedSelection, actual.ManagedInlineAnnotations);
        Assert.Equal(selection, actual.RuntimeInlineAnnotations);
        Assert.Equal(expected, resolver.Resolve(preset, new()));
    }

    // The compiler does one of three things: the levels of a mode differ only in what wasm-opt runs, overrides included.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.O2, FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os, FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.None, FinalWasmOptimization.O0)]
    public void TheLevelsOfAModeShareEverySettingButWasmOptsLevel(FinalWasmOptimization level, FinalWasmOptimization same)
    {
        var resolver = Create();
        foreach (var options in new WasmOptimizationOverrides?[]
                 {
                     null,
                     new(),
                     new(ManagedMethodInlining: ManagedMethodInlining.Disabled, LoopRotation: ManagedLoopRotation.Disabled),
                 })
        {
            Assert.Equal(resolver.Resolve(same, options) with { BackendPreset = level }, resolver.Resolve(level, options));
        }
    }

    // The dev loop patches the module it built, so it never starts from a snapshot: asking for one is the user's error.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void TheDevLoopRefusesAStartupSnapshot(FinalWasmOptimization preset)
    {
        var error = Assert.Throws<CompilerException>(() =>
            Create().Resolve(preset, new(StartupSnapshot: ManagedStartupSnapshot.Enabled)));

        Assert.Equal(DiagnosticCode.ComponentContract, error.Diagnostic.Code);
        Assert.Contains("startup snapshot", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(StartupSnapshotPolicy.Disabled,
            Create().Resolve(preset, new(StartupSnapshot: ManagedStartupSnapshot.Disabled)).StartupSnapshot);
    }

    // The dev loop compiles an edited method alone, so it cannot follow the whole program's values.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void TheDevLoopRefusesUntakenBranchElimination(FinalWasmOptimization preset)
    {
        var error = Assert.Throws<CompilerException>(() =>
            Create().Resolve(preset, new(UntakenBranchElimination: ManagedUntakenBranchElimination.Enabled)));

        Assert.Equal(DiagnosticCode.ComponentContract, error.Diagnostic.Code);
        Assert.Contains("NetWasmManagedUntakenBranchElimination", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    // The settings follow the mode the resolver is given, not the level's name.
    [Fact]
    public void TheModeDecidesTheSettings()
    {
        var resolver = new WasmOptimizationSettingsResolver(new FixedMode(ManagedOptimizationMode.Size));

        Assert.Equal(Create().Resolve(FinalWasmOptimization.Oz) with { BackendPreset = FinalWasmOptimization.O3 },
            resolver.Resolve(FinalWasmOptimization.O3));
        Assert.Throws<ArgumentNullException>(() => new WasmOptimizationSettingsResolver(null!));
    }

    private sealed class FixedMode(ManagedOptimizationMode mode) : IManagedOptimizationModeResolver
    {
        public ManagedOptimizationMode Resolve(FinalWasmOptimization level) => mode;
    }

    [Fact]
    public void TheOptimizerConvergesOnlyWhereAProjectAsks()
    {
        var resolver = Create();

        Assert.False(resolver.Resolve(FinalWasmOptimization.O3).Converge);
        Assert.False(resolver.Resolve(FinalWasmOptimization.Oz, new()).Converge);
        Assert.True(resolver.Resolve(FinalWasmOptimization.O3, new(Converge: true)).Converge);
    }

    // Every level's program has all its types unless the build leaves it open to more.
    [Fact]
    public void AProgramIsOpenToMoreTypesOnlyWhereTheBuildSaysSo()
    {
        var resolver = new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver());

        Assert.Equal(ProgramTypesPolicy.Closed, resolver.Resolve(FinalWasmOptimization.O0).ProgramTypes);
        Assert.Equal(ProgramTypesPolicy.Closed, resolver.Resolve(FinalWasmOptimization.O0, new()).ProgramTypes);
        Assert.Equal(ProgramTypesPolicy.Open,
            resolver.Resolve(FinalWasmOptimization.O0, new(ProgramTypes: ProgramTypesPolicy.Open)).ProgramTypes);
    }

    // The loop such a test makes is the class's own method's, which a patch may change.
    [Fact]
    public void AProgramAPatchMayChangeGetsNoClassTests()
    {
        var resolver = Create();

        Assert.Equal(MadeObjectClassTestPolicy.DeclaredClasses, resolver.Resolve(FinalWasmOptimization.O3, new()).MadeObjectClassTests);
        Assert.Equal(MadeObjectClassTestPolicy.Disabled,
            resolver.Resolve(FinalWasmOptimization.O3, new(ProgramTypes: ProgramTypesPolicy.Open)).MadeObjectClassTests);
    }

    // A patch may give a method that did nothing something to do, and leaves its entry as it was.
    [Fact]
    public void AProgramAPatchMayChangeKeepsItsEntriesCallingTheRuntime() =>
        Assert.Equal(EntryRuntimeCallPolicy.Always,
            Create().Resolve(FinalWasmOptimization.O3, new(ProgramTypes: ProgramTypesPolicy.Open)).EntryRuntimeCalls);

    // The presets that shrink merge similar functions; a project's choice counts at every preset.
    [Theory]
    [InlineData(FinalWasmOptimization.None, false)]
    [InlineData(FinalWasmOptimization.O0, false)]
    [InlineData(FinalWasmOptimization.O1, false)]
    [InlineData(FinalWasmOptimization.O2, false)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Os, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void TheSizePresetsMergeSimilarFunctions(FinalWasmOptimization preset, bool merges)
    {
        var resolver = Create();

        Assert.Equal(merges, resolver.Resolve(preset).MergeSimilarFunctions);
        Assert.Equal(merges, resolver.Resolve(preset, new()).MergeSimilarFunctions);
        Assert.True(resolver.Resolve(preset, new(MergeSimilarFunctions: true)).MergeSimilarFunctions);
        Assert.False(resolver.Resolve(preset, new(MergeSimilarFunctions: false)).MergeSimilarFunctions);
    }

    // Relaxed SIMD decides which engines run the module, so no level turns it on and every level honors it.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void RelaxedSimdIsUsedOnlyWhereAProjectAsks(FinalWasmOptimization preset)
    {
        var resolver = Create();

        Assert.False(resolver.Resolve(preset).RelaxedSimd);
        Assert.False(resolver.Resolve(preset, new()).RelaxedSimd);
        Assert.True(resolver.Resolve(preset, new(RelaxedSimd: true)).RelaxedSimd);
    }

    // The loop layout and the operand order read a merged module as any other, so merging similar functions keeps both.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MergingSimilarFunctionsKeepsTheLoopLayoutAndTheOperandOrder(bool merge)
    {
        var resolver = new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver());
        var options = new WasmOptimizationOverrides(MergeSimilarFunctions: merge);

        Assert.Equal(LoopBranchLayoutPolicy.FallThrough,
            resolver.Resolve(FinalWasmOptimization.O3, options).LoopBranchLayout);
        Assert.Equal(CommutativeOperandOrderPolicy.ByLocal, resolver.Resolve(FinalWasmOptimization.O1, options).CommutativeOperandOrder);
        Assert.Equal(CommutativeOperandOrderPolicy.ByLocal, resolver.Resolve(FinalWasmOptimization.Oz, options).CommutativeOperandOrder);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void NoPresetAssumesLowMemoryIsUnusedUnlessAProjectSaysSo(FinalWasmOptimization preset)
    {
        var resolver = Create();

        Assert.False(resolver.Resolve(preset).LowMemoryUnused);
        Assert.False(resolver.Resolve(preset, new()).LowMemoryUnused);
        Assert.False(resolver.Resolve(preset, new(LowMemoryUnused: false)).LowMemoryUnused);
        Assert.True(resolver.Resolve(preset, new(LowMemoryUnused: true)).LowMemoryUnused);
    }

    [Theory]
    [InlineData(ManagedInliningHints.IgnoreAggressive, WasmInlineAnnotationSelection.SizeAware)]
    [InlineData(ManagedInliningHints.Preserve, WasmInlineAnnotationSelection.Preserve)]
    public void ExplicitHintsOverrideEveryEnabledPreset(
        ManagedInliningHints hint, WasmInlineAnnotationSelection selection)
    {
        var resolver = Create();
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>().Where(value => value != FinalWasmOptimization.None))
        {
            // O0 runs no optimizer to read the runtime's hints.
            var runtimeSelection = preset switch
            {
                FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 =>
                    WasmInlineAnnotationSelection.Preserve,
                FinalWasmOptimization.O0 => WasmInlineAnnotationSelection.Remove,
                _ => WasmInlineAnnotationSelection.SizeAware,
            };
            var fieldHoisting = preset == FinalWasmOptimization.O0
                ? LoopInvariantFieldHoistingPolicy.Disabled
                : LoopInvariantFieldHoistingPolicy.NullChecks;
            var staticDataViews = preset == FinalWasmOptimization.O0
                ? StaticDataViewEliminationPolicy.Disabled
                : StaticDataViewEliminationPolicy.Conservative;
            var valuePromotion = preset == FinalWasmOptimization.O0
                ? AddressTakenValuePromotionPolicy.Disabled
                : AddressTakenValuePromotionPolicy.References;
            var methodInlining = preset switch
            {
                FinalWasmOptimization.O0 => ManagedMethodInliningPolicy.Disabled,
                FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 => ManagedMethodInliningPolicy.Speed,
                _ => ManagedMethodInliningPolicy.Loops,
            };
            var branchPrefixDuplication = preset switch
            {
                FinalWasmOptimization.O0 =>
                    BranchPrefixDuplicationPolicy.Disabled,
                FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or
                    FinalWasmOptimization.O3 =>
                    BranchPrefixDuplicationPolicy.Speed,
                _ => BranchPrefixDuplicationPolicy.SizeAware,
            };
            Assert.Equal(
                new(
                    preset,
                    Mode(preset),
                    selection,
                    runtimeSelection,
                    fieldHoisting,
                    staticDataViews,
                    valuePromotion,
                    methodInlining,
                    branchPrefixDuplication,
                    preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3
                        ? ScalarCallPreservationPolicy.Conservative
                        : preset is FinalWasmOptimization.Os or FinalWasmOptimization.Oz
                            ? ScalarCallPreservationPolicy.FloatingPoint
                            : ScalarCallPreservationPolicy.Disabled,
                    preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
                        ? ArrayBoundsCheckEliminationPolicy.Disabled
                        : ArrayBoundsCheckEliminationPolicy.Conservative,
                    preset is FinalWasmOptimization.O1 or FinalWasmOptimization.O2 or FinalWasmOptimization.O3 ? LoopUnrollingPolicy.Bounded : LoopUnrollingPolicy.Disabled,
                    WholeProgramDefault(preset) ? ConstantArgumentPropagationPolicy.Conservative : ConstantArgumentPropagationPolicy.Disabled,
                    WholeProgramDefault(preset) ? StaticArrayPopulationEliminationPolicy.Conservative : StaticArrayPopulationEliminationPolicy.Disabled,
                    WholeProgramDefault(preset) ? ConstantCallFoldingPolicy.Conservative : ConstantCallFoldingPolicy.Disabled,
                    preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? SwitchBitTestPolicy.Disabled : SwitchBitTestPolicy.Conservative,
                    preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? DevirtualizationPolicy.Disabled : DevirtualizationPolicy.ExactType,
                    preset is FinalWasmOptimization.None or FinalWasmOptimization.O0 ? AllocationEliminationPolicy.Disabled : AllocationEliminationPolicy.Unused,
                    LoopRotation(preset),
                    preset is FinalWasmOptimization.None or FinalWasmOptimization.O0
                        ? ArrayStoreCheckEliminationPolicy.Disabled : ArrayStoreCheckEliminationPolicy.ExactElementTypes,
                    StaticInitializationHoisting(preset),
                    SmallBlockOperations(preset),
                    DispatcherElimination(preset),
                    EmptyFinallyRemoval(preset),
                    StructScalarReplacement(preset),
                    AllocationScalarReplacement(preset),
                    IdempotentLoopCollapse(preset),
                    LoopStoreForwarding(preset),
                    ArrayLoopIdioms(preset),
                    LoopVectorization(preset),
                    PureCallReuse(preset),
                    FieldLoadReuse(preset),
                    ConditionalStoreMerging(preset),
                    InlineArrayData(preset),
                    QuotientReuse(preset),
                    IntegerCheckElimination(preset),
                    LoopInvariantExpressionHoisting: LoopInvariantExpressionHoisting(preset),
                    MulticastDispatch: MulticastDispatch(preset),
                    NewObjectNullCheckElimination: NewObjectNullCheckElimination(preset),
                    LoopStrengthReduction: LoopStrengthReduction(preset),
                    RangeBranchFolding: RangeBranchFolding(preset),
                    UnwrittenStaticFieldFolding: UnwrittenStaticFieldFolding(preset),
                    ObjectDispatch: ObjectDispatch(preset),
                    ConditionalSelects: ConditionalSelects(preset),
                    LocalSlotSharing: LocalSlotSharing(preset),
            IdleTargets: IdleTargets(preset),
                    RuntimeAsyncSuspension: RuntimeAsyncSuspension(preset),
                    ByRefNullCheckElimination: ByRefNullChecks(preset),
                    FinallyCloningBudget: FinallyCloningBudget(preset),
                    ObjectFusionBudget: ObjectFusionBudget(preset),
                    ObjectFusionTrialBudget: ObjectFusionTrialBudget(preset),
                    LocalStateThreadingGrowth: LocalStateThreadingGrowth(preset),
                    FusedStateThreadingGrowth: FusedStateThreadingGrowth(preset),
                    MadeObjectClassTests: MadeObjectClassTests(preset),
                    ReceiverFlowDispatch: ReceiverFlowDispatch(preset),
                    LoopVersionPlacement: LoopVersionPlacement(preset),
                    KnownArgumentSpecialization: KnownArgumentSpecialization(preset),
                    MergeSimilarFunctions: preset is FinalWasmOptimization.Os or FinalWasmOptimization.Oz,
                    LoopBranchLayout: LoopBranchLayout(preset),
                    CommutativeOperandOrder: CommutativeOperandOrder(preset),
                    LoopValueHolding: LoopValueHolding(preset),
                    ImplicitThrowFolding: ImplicitThrowFolding(preset),
                    SuspendPathOutlining: SuspendPathOutlining(preset),
                    DeadLoopDeletion: DeadLoopDeletion(preset),
                    TailRecursionElimination: TailRecursionElimination(preset),
                    DeadValueElimination: DeadValueElimination(preset),
                    StaticPreinitialization: StaticPreinitialization(preset),
                    ConstantMathFolding: ConstantMathFolding(preset),
                    StartupSnapshot: StartupSnapshot(preset),
                    EntryRuntimeCalls: EntryRuntimeCalls(preset),
                    ConditionalLoopVectorization: ConditionalLoopVectorization(preset),
                    UntakenBranchElimination: UntakenBranchElimination(preset)),
                resolver.Resolve(preset, new(hint)));
        }
    }

    [Theory]
    [InlineData(ManagedLoopInvariantFieldHoisting.Disabled,
        LoopInvariantFieldHoistingPolicy.Disabled)]
    [InlineData(ManagedLoopInvariantFieldHoisting.Enabled,
        LoopInvariantFieldHoistingPolicy.Conservative)]
    [InlineData(ManagedLoopInvariantFieldHoisting.NullChecks,
        LoopInvariantFieldHoistingPolicy.NullChecks)]
    public void ExplicitFieldHoistingOverridesEveryEnabledPreset(
        ManagedLoopInvariantFieldHoisting fieldHoisting,
        LoopInvariantFieldHoistingPolicy expected)
    {
        var resolver = Create();
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(
                expected,
                resolver.Resolve(
                    preset,
                    new(LoopInvariantFieldHoisting: fieldHoisting))
                    .LoopInvariantFieldHoisting);
        }
    }

    [Fact]
    public void DisabledFieldHoistingIsAcceptedWithoutFinalOptimization()
    {
        var settings = Create().Resolve(
            FinalWasmOptimization.None,
            new(LoopInvariantFieldHoisting:
                ManagedLoopInvariantFieldHoisting.Disabled));

        Assert.Equal(
            LoopInvariantFieldHoistingPolicy.Disabled,
            settings.LoopInvariantFieldHoisting);
    }

    [Fact]
    public void EnabledFieldHoistingRequiresFinalOptimization()
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(
            FinalWasmOptimization.None,
            new(LoopInvariantFieldHoisting:
                ManagedLoopInvariantFieldHoisting.Enabled)));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedInliningHints.IgnoreAggressive)]
    [InlineData(ManagedInliningHints.Preserve)]
    public void RejectsIneffectiveOverridesWithNone(ManagedInliningHints hint)
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(FinalWasmOptimization.None, new(hint)));
        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownPreset()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve((FinalWasmOptimization)255));
        Assert.Equal("level", error.ParamName);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    public void RejectsUnknownOverride(FinalWasmOptimization preset)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(preset, new((ManagedInliningHints)255)));
        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownFieldHoistingOverride()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(
            FinalWasmOptimization.O3,
            new(LoopInvariantFieldHoisting:
                (ManagedLoopInvariantFieldHoisting)255)));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedStaticDataViewElimination.Disabled,
        StaticDataViewEliminationPolicy.Disabled)]
    [InlineData(ManagedStaticDataViewElimination.Enabled,
        StaticDataViewEliminationPolicy.Conservative)]
    public void ExplicitStaticDataViewPolicyOverridesEveryEnabledPreset(
        ManagedStaticDataViewElimination option,
        StaticDataViewEliminationPolicy expected)
    {
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(
                expected,
                Create().Resolve(
                    preset,
                    new(StaticDataViewElimination: option))
                    .StaticDataViewElimination);
        }
    }

    [Fact]
    public void DisabledStaticDataViewEliminationIsAcceptedWithoutFinalOptimization()
    {
        var settings = Create().Resolve(
            FinalWasmOptimization.None,
            new(StaticDataViewElimination:
                ManagedStaticDataViewElimination.Disabled));

        Assert.Equal(
            StaticDataViewEliminationPolicy.Disabled,
            settings.StaticDataViewElimination);
    }

    [Fact]
    public void EnabledStaticDataViewEliminationRequiresFinalOptimization()
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(
            FinalWasmOptimization.None,
            new(StaticDataViewElimination:
                ManagedStaticDataViewElimination.Enabled)));

        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownStaticDataViewOverride()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(
            FinalWasmOptimization.O3,
            new(StaticDataViewElimination:
                (ManagedStaticDataViewElimination)255)));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedAddressTakenValuePromotion.Disabled,
        AddressTakenValuePromotionPolicy.Disabled)]
    [InlineData(ManagedAddressTakenValuePromotion.Enabled,
        AddressTakenValuePromotionPolicy.Conservative)]
    [InlineData(ManagedAddressTakenValuePromotion.References,
        AddressTakenValuePromotionPolicy.References)]
    public void ExplicitAddressTakenValuePromotionOverridesEveryEnabledPreset(
        ManagedAddressTakenValuePromotion option,
        AddressTakenValuePromotionPolicy expected)
    {
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(
                expected,
                Create().Resolve(
                    preset,
                    new(AddressTakenValuePromotion: option))
                    .AddressTakenValuePromotion);
        }
    }

    [Fact]
    public void DisabledAddressTakenValuePromotionIsAcceptedWithoutFinalOptimization()
    {
        var settings = Create().Resolve(
            FinalWasmOptimization.None,
            new(AddressTakenValuePromotion:
                ManagedAddressTakenValuePromotion.Disabled));

        Assert.Equal(
            AddressTakenValuePromotionPolicy.Disabled,
            settings.AddressTakenValuePromotion);
    }

    [Theory]
    [InlineData(ManagedAddressTakenValuePromotion.Enabled)]
    [InlineData(ManagedAddressTakenValuePromotion.References)]
    public void EnabledAddressTakenValuePromotionRequiresFinalOptimization(ManagedAddressTakenValuePromotion option)
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(
            FinalWasmOptimization.None,
            new(AddressTakenValuePromotion: option)));

        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownAddressTakenValuePromotionOverride()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(
            FinalWasmOptimization.O3,
            new(AddressTakenValuePromotion:
                (ManagedAddressTakenValuePromotion)255)));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedMethodInlining.Disabled, ManagedMethodInliningPolicy.Disabled)]
    [InlineData(ManagedMethodInlining.Enabled, ManagedMethodInliningPolicy.Speed)]
    [InlineData(ManagedMethodInlining.Loops, ManagedMethodInliningPolicy.Loops)]
    public void ExplicitManagedMethodInliningOverridesEveryEnabledPreset(
        ManagedMethodInlining option,
        ManagedMethodInliningPolicy expected)
    {
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(
                expected,
                Create().Resolve(
                    preset,
                    new(ManagedMethodInlining: option))
                    .ManagedMethodInlining);
        }
    }

    // Replacing an object by its fields brings callees into the method too, so it goes with the switch.
    [Theory]
    [InlineData(ManagedMethodInlining.Disabled, false)]
    [InlineData(ManagedMethodInlining.Enabled, true)]
    [InlineData(ManagedMethodInlining.Loops, true)]
    public void NoCalleeComesIntoAMethodForItsObjectsWhereInliningIsOff(ManagedMethodInlining option, bool fuses)
    {
        foreach (var preset in new[] { FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz })
        {
            var settings = Create().Resolve(preset, new(ManagedMethodInlining: option));
            Assert.Equal(fuses ? (ObjectFusionBudget(preset), ObjectFusionTrialBudget(preset)) : (0, 0),
                (settings.ObjectFusionBudget, settings.ObjectFusionTrialBudget));
        }
    }

    [Fact]
    public void DisabledManagedMethodInliningIsAcceptedWithoutFinalOptimization()
    {
        var settings = Create().Resolve(
            FinalWasmOptimization.None,
            new(ManagedMethodInlining: ManagedMethodInlining.Disabled));

        Assert.Equal(
            ManagedMethodInliningPolicy.Disabled,
            settings.ManagedMethodInlining);
    }

    [Theory]
    [InlineData(ManagedMethodInlining.Enabled)]
    [InlineData(ManagedMethodInlining.Loops)]
    public void EnabledManagedMethodInliningRequiresFinalOptimization(ManagedMethodInlining option)
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(
            FinalWasmOptimization.None,
            new(ManagedMethodInlining: option)));

        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownManagedMethodInliningOverride()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(
            FinalWasmOptimization.O3,
            new(ManagedMethodInlining: (ManagedMethodInlining)255)));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedBranchPrefixDuplication.Disabled,
        BranchPrefixDuplicationPolicy.Disabled)]
    [InlineData(ManagedBranchPrefixDuplication.Enabled,
        BranchPrefixDuplicationPolicy.Speed)]
    public void ExplicitBranchPrefixDuplicationOverridesEveryEnabledPreset(
        ManagedBranchPrefixDuplication option,
        BranchPrefixDuplicationPolicy expected)
    {
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(
                expected,
                Create().Resolve(
                    preset,
                    new(BranchPrefixDuplication: option))
                    .BranchPrefixDuplication);
        }
    }

    [Fact]
    public void DisabledBranchPrefixDuplicationIsAcceptedWithoutFinalOptimization()
    {
        var settings = Create().Resolve(
            FinalWasmOptimization.None,
            new(BranchPrefixDuplication:
                ManagedBranchPrefixDuplication.Disabled));

        Assert.Equal(
            BranchPrefixDuplicationPolicy.Disabled,
            settings.BranchPrefixDuplication);
    }

    [Fact]
    public void EnabledBranchPrefixDuplicationRequiresFinalOptimization()
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(
            FinalWasmOptimization.None,
            new(BranchPrefixDuplication:
                ManagedBranchPrefixDuplication.Enabled)));

        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownBranchPrefixDuplicationOverride()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(
            FinalWasmOptimization.O3,
            new(BranchPrefixDuplication:
                (ManagedBranchPrefixDuplication)255)));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedScalarCallPreservation.Disabled, ScalarCallPreservationPolicy.Disabled)]
    [InlineData(ManagedScalarCallPreservation.Enabled, ScalarCallPreservationPolicy.Conservative)]
    public void ExplicitScalarCallPreservationOverridesEveryEnabledPreset(
        ManagedScalarCallPreservation option,
        ScalarCallPreservationPolicy expected)
    {
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(expected, Create().Resolve(preset,
                new(ScalarCallPreservation: option)).ScalarCallPreservation);
        }
    }

    [Fact]
    public void DisabledScalarCallPreservationIsAcceptedWithoutFinalOptimization()
    {
        Assert.Equal(ScalarCallPreservationPolicy.Disabled,
            Create().Resolve(FinalWasmOptimization.None,
                new(ScalarCallPreservation: ManagedScalarCallPreservation.Disabled))
                .ScalarCallPreservation);
    }

    [Fact]
    public void EnabledScalarCallPreservationRequiresFinalOptimization()
    {
        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(
            FinalWasmOptimization.None,
            new(ScalarCallPreservation: ManagedScalarCallPreservation.Enabled)));
        Assert.Equal("options", error.ParamName);
    }

    [Fact]
    public void RejectsUnknownScalarCallPreservationOverride()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(
            FinalWasmOptimization.O3,
            new(ScalarCallPreservation: (ManagedScalarCallPreservation)255)));
        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(ManagedArrayBoundsCheckElimination.Disabled, ArrayBoundsCheckEliminationPolicy.Disabled)]
    [InlineData(ManagedArrayBoundsCheckElimination.Enabled, ArrayBoundsCheckEliminationPolicy.Conservative)]
    public void ExplicitArrayBoundsSelectionOverridesEachEnabledPreset(
        ManagedArrayBoundsCheckElimination option, ArrayBoundsCheckEliminationPolicy expected)
    {
        foreach (var preset in Enum.GetValues<FinalWasmOptimization>()
                     .Where(value => value != FinalWasmOptimization.None))
        {
            Assert.Equal(expected, Create().Resolve(preset,
                new(ArrayBoundsCheckElimination: option)).ArrayBoundsCheckElimination);
        }
    }

    [Fact]
    public void DisabledArrayOptimizationsAreAcceptedWithoutFinalOptimization()
    {
        var settings = Create().Resolve(FinalWasmOptimization.None,
            new(ArrayBoundsCheckElimination: ManagedArrayBoundsCheckElimination.Disabled,
                LoopUnrolling: ManagedLoopUnrolling.Disabled));

        Assert.Equal(ArrayBoundsCheckEliminationPolicy.Disabled, settings.ArrayBoundsCheckElimination);
        Assert.Equal(LoopUnrollingPolicy.Disabled, settings.LoopUnrolling);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnabledArrayOptimizationsRequireFinalOptimization(bool unrolling)
    {
        var options = unrolling
            ? new WasmOptimizationOverrides(LoopUnrolling: ManagedLoopUnrolling.Enabled)
            : new WasmOptimizationOverrides(ArrayBoundsCheckElimination: ManagedArrayBoundsCheckElimination.Enabled);

        var error = Assert.Throws<ArgumentException>(() => Create().Resolve(FinalWasmOptimization.None, options));

        Assert.Equal("options", error.ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsUnknownArrayOptimizationSelections(bool unrolling)
    {
        var options = unrolling
            ? new WasmOptimizationOverrides(LoopUnrolling: (ManagedLoopUnrolling)255)
            : new WasmOptimizationOverrides(ArrayBoundsCheckElimination: (ManagedArrayBoundsCheckElimination)255);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Create().Resolve(FinalWasmOptimization.O3, options));

        Assert.Equal("options", error.ParamName);
    }

    private static IWasmOptimizationSettingsResolver Create() =>
        Assert.IsAssignableFrom<IWasmOptimizationSettingsResolver>(new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()));

    // The checked mode is allowed at every level. It turns off what would read a register where the compiler emitted a
    // load, and changes no other setting.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheCheckedModeTurnsOffOnlyTheHeldValues(FinalWasmOptimization preset)
    {
        var resolver = Create();

        Assert.Equal(resolver.Resolve(preset) with
        {
            CheckedMode = ManagedCheckedMode.Proofs,
            LoopValueHolding = LoopValueHoldingPolicy.Disabled,
        },
            resolver.Resolve(preset, new(CheckedMode: ManagedCheckedMode.Proofs)));
    }
}
