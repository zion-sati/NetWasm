// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class EmissionPolicySelectorTests
{
    private static readonly WasmEmissionRequest Request = WasmEmissionRequest.Create(ValidationTestData.Method(),
        ValidationTestData.Lower(ValidationTestData.Program()).Methods, ValidationTestData.Program().RootMaps, [],
        new Dictionary<string, NetWasm.Compiler.Core.EntityKey>());

    [Fact]
    public void DisabledPoliciesAskForNothing()
    {
        var selected = Select(EmissionFixtures.Settings() with
        {
            AddressTakenValuePromotion = AddressTakenValuePromotionPolicy.Disabled,
            LoopInvariantFieldHoisting = LoopInvariantFieldHoistingPolicy.Disabled,
            ArrayStoreCheckElimination = ArrayStoreCheckEliminationPolicy.Disabled,
            ScalarCallPreservation = ScalarCallPreservationPolicy.Disabled,
            SmallBlockOperations = SmallBlockOperationPolicy.Bulk,
            InlineArrayData = InlineArrayDataPolicy.Disabled,
            MulticastDispatch = MulticastDispatchPolicy.Shared,
            ImplicitThrowFolding = ImplicitThrowFoldingPolicy.Disabled,
            SuspendPathOutlining = SuspendPathOutliningPolicy.Disabled,
        });

        Assert.Equal([false, false, false, false, false, false, false, false, false, false, false, false], Choices(selected));
    }

    [Fact]
    public void EveryPolicyAsksForItsEmission()
    {
        var selected = Select(EmissionFixtures.Settings() with
        {
            RuntimeInlineAnnotations = WasmInlineAnnotationSelection.Preserve,
            AddressTakenValuePromotion = AddressTakenValuePromotionPolicy.References,
            LoopInvariantFieldHoisting = LoopInvariantFieldHoistingPolicy.NullChecks,
            ArrayStoreCheckElimination = ArrayStoreCheckEliminationPolicy.ExactElementTypes,
            ScalarCallPreservation = ScalarCallPreservationPolicy.Conservative,
            SmallBlockOperations = SmallBlockOperationPolicy.Inline,
            InlineArrayData = InlineArrayDataPolicy.Inline,
            MulticastDispatch = MulticastDispatchPolicy.Inline,
            ImplicitThrowFolding = ImplicitThrowFoldingPolicy.SharedBlocks,
            SuspendPathOutlining = SuspendPathOutliningPolicy.Outlined,
            LoopRotation = LoopRotationPolicy.Guarded,
            BranchPrefixDuplication = BranchPrefixDuplicationPolicy.Speed,
        });

        Assert.Equal([true, true, true, true, true, true, true, true, true, true, true, true], Choices(selected));
        Assert.Equal(LoopRotationPolicy.Guarded, selected.LoopRotation);
        Assert.Equal(BranchPrefixDuplicationPolicy.Speed, selected.BranchPrefixDuplication);
    }

    [Fact]
    public void ConservativePoliciesLeaveOutReferencesAndNullChecks()
    {
        var selected = Select(EmissionFixtures.Settings() with
        {
            AddressTakenValuePromotion = AddressTakenValuePromotionPolicy.Conservative,
            LoopInvariantFieldHoisting = LoopInvariantFieldHoistingPolicy.Conservative,
        });

        Assert.Equal([true, false, true, false], Choices(selected)[..4]);
    }

    private static WasmEmissionRequest Select(WasmOptimizationSettings settings) =>
        new EmissionPolicySelector().Select(Request, settings);

    private static bool[] Choices(WasmEmissionRequest request) =>
    [
        request.EnableAddressTakenAggregatePromotion, request.EnableAggregateReferenceLanes, request.EnableArrayMetadataCaching,
        request.HoistArrayNullChecks, request.EliminateArrayStoreChecks, request.EnableScalarCallPreservation,
        request.InlineSmallBlockOperations, request.InlineArrayData, request.InlineObjectAllocation, request.InlineMulticastDispatch,
        request.FoldImplicitThrows, request.OutlineSuspendPaths,
    ];
}
