// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public interface IManagedCompilerOptimizationOverridesParser
{
    WasmOptimizationOverrides? Parse(
        string? loopInvariantFieldHoisting,
        string? staticDataViewElimination,
        string? addressTakenValuePromotion,
        string? managedMethodInlining = null,
        string? branchPrefixDuplication = null,
        string? scalarCallPreservation = null,
        string? arrayBoundsCheckElimination = null,
        string? loopUnrolling = null,
        string? constantArgumentPropagation = null,
        string? staticArrayPopulationElimination = null,
        string? constantCallFolding = null,
        string? switchBitTests = null,
        string? devirtualization = null,
        string? allocationElimination = null,
        string? loopRotation = null,
        string? arrayStoreCheckElimination = null,
        string? dispatcherElimination = null,
        string? emptyFinallyRemoval = null,
        string? structScalarReplacement = null,
        string? allocationScalarReplacement = null,
        string? idempotentLoopCollapse = null,
        string? loopStoreForwarding = null,
        string? arrayLoopIdioms = null,
        string? loopVectorization = null,
        string? pureCallReuse = null,
        string? fieldLoadReuse = null,
        string? conditionalStoreMerging = null,
        string? inlineArrayData = null,
        string? quotientReuse = null,
        string? integerCheckElimination = null,
        string? loopInvariantExpressionHoisting = null,
        string? multicastInlineDispatch = null,
        string? newObjectNullCheckElimination = null,
        string? loopStrengthReduction = null,
        string? rangeBranchFolding = null,
        string? unwrittenStaticFieldFolding = null,
        string? conditionalSelects = null,
        string? byRefNullCheckElimination = null,
        string? knownArgumentSpecialization = null,
        string? deadLoopDeletion = null,
        string? tailRecursionElimination = null,
        string? deadValueElimination = null,
        string? staticPreinitialization = null,
        string? constantMathFolding = null);
}
