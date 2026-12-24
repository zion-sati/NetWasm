// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Inlining;

namespace NetWasm.Compiler.ComponentModel.Optimization;

public sealed record WasmOptimizationSettings(
    // The level wasm-opt runs at.
    FinalWasmOptimization BackendPreset,
    // What the compiler itself optimizes for at that level.
    ManagedOptimizationMode Mode,
    WasmInlineAnnotationSelection ManagedInlineAnnotations,
    WasmInlineAnnotationSelection RuntimeInlineAnnotations,
    LoopInvariantFieldHoistingPolicy LoopInvariantFieldHoisting =
        LoopInvariantFieldHoistingPolicy.Disabled,
    StaticDataViewEliminationPolicy StaticDataViewElimination =
        StaticDataViewEliminationPolicy.Disabled,
    AddressTakenValuePromotionPolicy AddressTakenValuePromotion =
        AddressTakenValuePromotionPolicy.Disabled,
    ManagedMethodInliningPolicy ManagedMethodInlining =
        ManagedMethodInliningPolicy.Disabled,
    BranchPrefixDuplicationPolicy BranchPrefixDuplication =
        BranchPrefixDuplicationPolicy.Disabled,
    ScalarCallPreservationPolicy ScalarCallPreservation =
        ScalarCallPreservationPolicy.Disabled,
    ArrayBoundsCheckEliminationPolicy ArrayBoundsCheckElimination =
        ArrayBoundsCheckEliminationPolicy.Disabled,
    LoopUnrollingPolicy LoopUnrolling = LoopUnrollingPolicy.Disabled,
    ConstantArgumentPropagationPolicy ConstantArgumentPropagation = ConstantArgumentPropagationPolicy.Disabled,
    StaticArrayPopulationEliminationPolicy StaticArrayPopulationElimination = StaticArrayPopulationEliminationPolicy.Disabled,
    ConstantCallFoldingPolicy ConstantCallFolding = ConstantCallFoldingPolicy.Disabled,
    SwitchBitTestPolicy SwitchBitTests = SwitchBitTestPolicy.Disabled,
    DevirtualizationPolicy Devirtualization = DevirtualizationPolicy.Disabled,
    AllocationEliminationPolicy AllocationElimination = AllocationEliminationPolicy.Disabled,
    LoopRotationPolicy LoopRotation = LoopRotationPolicy.Disabled,
    ArrayStoreCheckEliminationPolicy ArrayStoreCheckElimination =
        ArrayStoreCheckEliminationPolicy.Disabled,
    StaticInitializationHoistingPolicy StaticInitializationHoisting =
        StaticInitializationHoistingPolicy.Disabled,
    SmallBlockOperationPolicy SmallBlockOperations = SmallBlockOperationPolicy.Bulk,
    DispatcherEliminationPolicy DispatcherElimination = DispatcherEliminationPolicy.Disabled,
    EmptyFinallyRemovalPolicy EmptyFinallyRemoval = EmptyFinallyRemovalPolicy.Disabled,
    StructScalarReplacementPolicy StructScalarReplacement = StructScalarReplacementPolicy.Disabled,
    AllocationScalarReplacementPolicy AllocationScalarReplacement = AllocationScalarReplacementPolicy.Disabled,
    IdempotentLoopCollapsePolicy IdempotentLoopCollapse = IdempotentLoopCollapsePolicy.Disabled,
    LoopStoreForwardingPolicy LoopStoreForwarding = LoopStoreForwardingPolicy.Disabled,
    ArrayLoopIdiomPolicy ArrayLoopIdioms = ArrayLoopIdiomPolicy.Disabled,
    LoopVectorizationPolicy LoopVectorization = LoopVectorizationPolicy.Disabled,
    PureCallReusePolicy PureCallReuse = PureCallReusePolicy.Disabled,
    FieldLoadReusePolicy FieldLoadReuse = FieldLoadReusePolicy.Disabled,
    ConditionalStoreMergingPolicy ConditionalStoreMerging = ConditionalStoreMergingPolicy.Disabled,
    InlineArrayDataPolicy InlineArrayData = InlineArrayDataPolicy.Disabled,
    QuotientReusePolicy QuotientReuse = QuotientReusePolicy.Disabled,
    IntegerCheckEliminationPolicy IntegerCheckElimination = IntegerCheckEliminationPolicy.Disabled,
    // Whether wasm-opt repeats the preset until the module stops shrinking (O1 and above).
    bool Converge = false,
    LoopInvariantExpressionHoistingPolicy LoopInvariantExpressionHoisting = LoopInvariantExpressionHoistingPolicy.Disabled,
    MulticastDispatchPolicy MulticastDispatch = MulticastDispatchPolicy.Shared,
    // Whether wasm-opt may assume the first KiB of memory is unused and fold constant address
    // adds into load and store offsets (O1 and above).
    bool LowMemoryUnused = false,
    NewObjectNullCheckEliminationPolicy NewObjectNullCheckElimination = NewObjectNullCheckEliminationPolicy.Disabled,
    LoopStrengthReductionPolicy LoopStrengthReduction = LoopStrengthReductionPolicy.Disabled,
    RangeBranchFoldingPolicy RangeBranchFolding = RangeBranchFoldingPolicy.Disabled,
    UnwrittenStaticFieldFoldingPolicy UnwrittenStaticFieldFolding = UnwrittenStaticFieldFoldingPolicy.Disabled,
    ObjectDispatchPolicy ObjectDispatch = ObjectDispatchPolicy.SharedAtLargeSites,
    ConditionalSelectPolicy ConditionalSelects = ConditionalSelectPolicy.Disabled,
    LocalSlotSharingPolicy LocalSlotSharing = LocalSlotSharingPolicy.Disabled,
    RuntimeAsyncSuspensionPolicy RuntimeAsyncSuspension = RuntimeAsyncSuspensionPolicy.Local,
    ByRefNullCheckEliminationPolicy ByRefNullCheckElimination = ByRefNullCheckEliminationPolicy.Disabled,
    // How many instructions a finally's copies may take (its handler's instructions times its targets) for its normal
    // exits to run them in place of the handler (FinallyCloner); 0 copies none.
    int FinallyCloningBudget = 0,
    ReceiverFlowDispatchPolicy ReceiverFlowDispatch = ReceiverFlowDispatchPolicy.GenericVirtualCalls,
    LoopVersionPlacementPolicy LoopVersionPlacement = LoopVersionPlacementPolicy.InFunction,
    KnownArgumentSpecializationPolicy KnownArgumentSpecialization = KnownArgumentSpecializationPolicy.Disabled,
    // Whether wasm-opt merges functions that differ only in constants and call targets (O1 and above).
    bool MergeSimilarFunctions = false,
    // How the final module's loops place their conditional exits and back-edge tests, after the last wasm-opt pass.
    LoopBranchLayoutPolicy LoopBranchLayout = LoopBranchLayoutPolicy.Disabled,
    // Whether the final module's commutative integer operations order their operands by local, after the last wasm-opt
    // pass.
    CommutativeOperandOrderPolicy CommutativeOperandOrder = CommutativeOperandOrderPolicy.Disabled,
    // Where a function's failed checks throw from: each at its check, or one block per exception kind.
    ImplicitThrowFoldingPolicy ImplicitThrowFolding = ImplicitThrowFoldingPolicy.Disabled,
    // Where an await's suspension runs: in its method's function, or in a function of its own.
    SuspendPathOutliningPolicy SuspendPathOutlining = SuspendPathOutliningPolicy.Disabled,
    // Whether a finite loop whose work nothing reads is removed.
    DeadLoopDeletionPolicy DeadLoopDeletion = DeadLoopDeletionPolicy.Disabled,
    // Whether a static method's tail calls of itself become a loop.
    TailRecursionEliminationPolicy TailRecursionElimination = TailRecursionEliminationPolicy.Disabled,
    // Whether a value nothing later reads, which cannot throw or write memory, is computed.
    DeadValueEliminationPolicy DeadValueElimination = DeadValueEliminationPolicy.Disabled,
    // Whether a type whose static constructor only stores constants starts with them in its static data.
    StaticPreinitializationPolicy StaticPreinitialization = StaticPreinitializationPolicy.Disabled,
    // Whether MathF.Sin, Cos and Tan of a constant become their values.
    ConstantMathFoldingPolicy ConstantMathFolding = ConstantMathFoldingPolicy.Disabled);
