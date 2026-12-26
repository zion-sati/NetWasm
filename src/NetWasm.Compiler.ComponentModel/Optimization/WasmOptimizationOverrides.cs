// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public sealed record WasmOptimizationOverrides(
    ManagedInliningHints ManagedInliningHints = ManagedInliningHints.Auto,
    ManagedLoopInvariantFieldHoisting LoopInvariantFieldHoisting =
        ManagedLoopInvariantFieldHoisting.Auto,
    ManagedStaticDataViewElimination StaticDataViewElimination =
        ManagedStaticDataViewElimination.Auto,
    ManagedAddressTakenValuePromotion AddressTakenValuePromotion =
        ManagedAddressTakenValuePromotion.Auto,
    ManagedMethodInlining ManagedMethodInlining = ManagedMethodInlining.Auto,
    ManagedBranchPrefixDuplication BranchPrefixDuplication =
        ManagedBranchPrefixDuplication.Auto,
    ManagedScalarCallPreservation ScalarCallPreservation =
        ManagedScalarCallPreservation.Auto,
    ManagedArrayBoundsCheckElimination ArrayBoundsCheckElimination =
        ManagedArrayBoundsCheckElimination.Auto,
    ManagedLoopUnrolling LoopUnrolling = ManagedLoopUnrolling.Auto,
    ManagedConstantArgumentPropagation ConstantArgumentPropagation = ManagedConstantArgumentPropagation.Auto,
    ManagedStaticArrayPopulationElimination StaticArrayPopulationElimination = ManagedStaticArrayPopulationElimination.Auto,
    ManagedConstantCallFolding ConstantCallFolding = ManagedConstantCallFolding.Auto,
    ManagedSwitchBitTests SwitchBitTests = ManagedSwitchBitTests.Auto,
    ManagedDevirtualization Devirtualization = ManagedDevirtualization.Auto,
    ManagedAllocationElimination AllocationElimination = ManagedAllocationElimination.Auto,
    ManagedLoopRotation LoopRotation = ManagedLoopRotation.Auto,
    ManagedArrayStoreCheckElimination ArrayStoreCheckElimination =
        ManagedArrayStoreCheckElimination.Auto,
    ManagedDispatcherElimination DispatcherElimination =
        ManagedDispatcherElimination.Auto,
    ManagedEmptyFinallyRemoval EmptyFinallyRemoval =
        ManagedEmptyFinallyRemoval.Auto,
    ManagedStructScalarReplacement StructScalarReplacement =
        ManagedStructScalarReplacement.Auto,
    ManagedAllocationScalarReplacement AllocationScalarReplacement =
        ManagedAllocationScalarReplacement.Auto,
    ManagedIdempotentLoopCollapse IdempotentLoopCollapse =
        ManagedIdempotentLoopCollapse.Auto,
    ManagedLoopStoreForwarding LoopStoreForwarding =
        ManagedLoopStoreForwarding.Auto,
    ManagedArrayLoopIdioms ArrayLoopIdioms =
        ManagedArrayLoopIdioms.Auto,
    ManagedLoopVectorization LoopVectorization =
        ManagedLoopVectorization.Auto,
    ManagedPureCallReuse PureCallReuse =
        ManagedPureCallReuse.Auto,
    ManagedFieldLoadReuse FieldLoadReuse =
        ManagedFieldLoadReuse.Auto,
    ManagedConditionalStoreMerging ConditionalStoreMerging =
        ManagedConditionalStoreMerging.Auto,
    ManagedInlineArrayData InlineArrayData =
        ManagedInlineArrayData.Auto,
    ManagedQuotientReuse QuotientReuse =
        ManagedQuotientReuse.Auto,
    ManagedIntegerCheckElimination IntegerCheckElimination =
        ManagedIntegerCheckElimination.Auto,
    // Repeats wasm-opt's preset until the module stops shrinking. Opt-in: on DoomSharp it
    // doubled the optimizer's time for 0.04-0.12% of size and no measured speed.
    bool Converge = false,
    ManagedLoopInvariantExpressionHoisting LoopInvariantExpressionHoisting =
        ManagedLoopInvariantExpressionHoisting.Auto,
    ManagedMulticastInlineDispatch MulticastInlineDispatch =
        ManagedMulticastInlineDispatch.Auto,
    ManagedNewObjectNullCheckElimination NewObjectNullCheckElimination =
        ManagedNewObjectNullCheckElimination.Auto,
    ManagedLoopStrengthReduction LoopStrengthReduction =
        ManagedLoopStrengthReduction.Auto,
    ManagedRangeBranchFolding RangeBranchFolding =
        ManagedRangeBranchFolding.Auto,
    ManagedUnwrittenStaticFieldFolding UnwrittenStaticFieldFolding =
        ManagedUnwrittenStaticFieldFolding.Auto,
    // Lets wasm-opt assume the first KiB of memory is unused; null keeps the preset's default.
    bool? LowMemoryUnused = null,
    ManagedConditionalSelects ConditionalSelects = ManagedConditionalSelects.Auto,
    ManagedByRefNullCheckElimination ByRefNullCheckElimination = ManagedByRefNullCheckElimination.Auto,
    ManagedKnownArgumentSpecialization KnownArgumentSpecialization = ManagedKnownArgumentSpecialization.Auto,
    ManagedDeadLoopDeletion DeadLoopDeletion = ManagedDeadLoopDeletion.Auto,
    // Has wasm-opt merge functions that differ only in constants and call targets. Opt-in: the output then needs
    // typed function references, and the merged functions call through them.
    bool MergeSimilarFunctions = false,
    ManagedTailRecursionElimination TailRecursionElimination = ManagedTailRecursionElimination.Auto,
    ManagedDeadValueElimination DeadValueElimination = ManagedDeadValueElimination.Auto,
    ManagedStaticPreinitialization StaticPreinitialization = ManagedStaticPreinitialization.Auto,
    ManagedConstantMathFolding ConstantMathFolding = ManagedConstantMathFolding.Auto,
    ManagedStartupSnapshot StartupSnapshot = ManagedStartupSnapshot.Auto,
    ManagedConditionalLoopVectorization ConditionalLoopVectorization = ManagedConditionalLoopVectorization.Auto,
    ManagedUntakenBranchElimination UntakenBranchElimination = ManagedUntakenBranchElimination.Auto,
    ManagedCheckedMode CheckedMode = ManagedCheckedMode.Disabled,
    // Lowers the vector operations whose contract lets the result depend on the hardware to relaxed SIMD. Opt-in: the
    // output then runs only on engines with relaxed SIMD, and those results may differ between them.
    bool RelaxedSimd = false,
    // Inlines methods with exception regions as if they had none. No level does, and no project option sets it: it is how
    // the compiler's tests reach that inlining in every shape.
    bool InlineProtectedMethods = false,
    // Whether the types the program allocates are all it will ever have; a hot-reload build's are not.
    ProgramTypesPolicy ProgramTypes = ProgramTypesPolicy.Closed,
    // What a compile served from the last one may add to its module; a hot-reload build's edits may add what they need.
    PatchAppendPolicy PatchAppends = PatchAppendPolicy.Nothing,
    // The assemblies whose methods no caller may rely on the bodies of; null for none.
    PatchableAssemblies? PatchableAssemblies = null);
