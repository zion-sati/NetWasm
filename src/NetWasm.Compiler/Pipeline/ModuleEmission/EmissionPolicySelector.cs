// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class EmissionPolicySelector(IStartupSnapshotSelector snapshots) : IEmissionPolicySelector
{
    private readonly IStartupSnapshotSelector _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));

    public WasmEmissionRequest Select(WasmEmissionRequest request, WasmOptimizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(settings);
        return request with
        {
            EnableAddressTakenAggregatePromotion =
                settings.AddressTakenValuePromotion !=
                AddressTakenValuePromotionPolicy.Disabled,
            EnableAggregateReferenceLanes =
                settings.AddressTakenValuePromotion ==
                AddressTakenValuePromotionPolicy.References,
            BranchPrefixDuplication = settings.BranchPrefixDuplication,
            EnableArrayMetadataCaching =
                settings.LoopInvariantFieldHoisting !=
                LoopInvariantFieldHoistingPolicy.Disabled,
            HoistArrayNullChecks =
                settings.LoopInvariantFieldHoisting ==
                LoopInvariantFieldHoistingPolicy.NullChecks,
            LoopRotation = settings.LoopRotation,
            EliminateArrayStoreChecks =
                settings.ArrayStoreCheckElimination ==
                ArrayStoreCheckEliminationPolicy.ExactElementTypes,
            // A barebones module has no runtime to report a wrong proof or a bad access to.
            VerifyProofs = !request.Barebones && settings.CheckedMode != ManagedCheckedMode.Disabled,
            CheckAccesses = !request.Barebones && settings.CheckedMode == ManagedCheckedMode.Memory,
            EnableScalarCallPreservation =
                settings.ScalarCallPreservation ==
                ScalarCallPreservationPolicy.Conservative,
            InlineSmallBlockOperations =
                settings.SmallBlockOperations ==
                SmallBlockOperationPolicy.Inline,
            RelaxedSimd = settings.RelaxedSimd,
            InlineArrayData =
                settings.InlineArrayData ==
                InlineArrayDataPolicy.Inline,
            // allocate_object's extra argument pays only where the runtime's
            // inline hints are kept, so the inlined allocation bumps a constant run.
            InlineObjectAllocation =
                settings.RuntimeInlineAnnotations ==
                WasmInlineAnnotationSelection.Preserve,
            InlineMulticastDispatch =
                settings.MulticastDispatch ==
                MulticastDispatchPolicy.Inline,
            // A check that traps calls no throw function a shared block could call for it.
            FoldImplicitThrows =
                !request.Barebones &&
                settings.ImplicitThrowFolding ==
                ImplicitThrowFoldingPolicy.SharedBlocks,
            OutlineSuspendPaths =
                settings.SuspendPathOutlining ==
                SuspendPathOutliningPolicy.Outlined,
            PatchReserve = settings.ProgramTypes == ProgramTypesPolicy.Open ? PatchReserve.HotReload : PatchReserve.None,
            SnapshotStartup = _snapshots.Selects(settings.StartupSnapshot, request.RegisteredTypeCount),
        };
    }
}
