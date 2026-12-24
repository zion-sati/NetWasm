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
            StartupSnapshot = StartupSnapshotPolicy.Disabled,
        });

        Assert.Equal([false, false, false, false, false, false, false, false, false, false, false, false, false, false], Choices(selected));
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
            StartupSnapshot = StartupSnapshotPolicy.RuntimeSetup,
            RelaxedSimd = true,
            LoopRotation = LoopRotationPolicy.Guarded,
            BranchPrefixDuplication = BranchPrefixDuplicationPolicy.Speed,
        });

        Assert.Equal([true, true, true, true, true, true, true, true, true, true, true, true, true, true], Choices(selected));
        Assert.Equal(LoopRotationPolicy.Guarded, selected.LoopRotation);
        Assert.Equal(BranchPrefixDuplicationPolicy.Speed, selected.BranchPrefixDuplication);
    }

    [Fact]
    public void AProgramOpenToMoreTypesReservesRoomForItsPatches()
    {
        Assert.Same(PatchReserve.None, Select(EmissionFixtures.Settings()).PatchReserve);
        Assert.Same(PatchReserve.HotReload,
            Select(EmissionFixtures.Settings() with { ProgramTypes = ProgramTypesPolicy.Open }).PatchReserve);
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

    // A check that traps is one instruction, less than a branch to a shared block.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThrowsAreFoldedOnlyWhereChecksThrow(bool trap)
    {
        var settings = EmissionFixtures.Settings() with { ImplicitThrowFolding = ImplicitThrowFoldingPolicy.SharedBlocks };

        var selected = new EmissionPolicySelector(new StartupSnapshotSelector()).Select(Request with { Barebones = trap }, settings);

        Assert.Equal(!trap, selected.FoldImplicitThrows);
    }

    [Theory]
    [InlineData(ManagedCheckedMode.Disabled, false, false)]
    [InlineData(ManagedCheckedMode.Proofs, true, false)]
    [InlineData(ManagedCheckedMode.Memory, true, true)]
    public void TheCheckedModeVerifiesTheProofsAndThenTheAccesses(ManagedCheckedMode mode, bool verifies, bool checksAccesses)
    {
        var selected = Select(EmissionFixtures.Settings() with { CheckedMode = mode });

        Assert.Equal(verifies, selected.VerifyProofs);
        Assert.Equal(checksAccesses, selected.CheckAccesses);
    }

    // Checked mode reports through the runtime, which a barebones module has none of.
    [Theory]
    [InlineData(ManagedCheckedMode.Proofs)]
    [InlineData(ManagedCheckedMode.Memory)]
    public void ABarebonesModuleHasNoCheckedMode(ManagedCheckedMode mode)
    {
        var selected = new EmissionPolicySelector(new StartupSnapshotSelector()).Select(Request with { Barebones = true },
            EmissionFixtures.Settings() with { CheckedMode = mode });

        Assert.False(selected.VerifyProofs);
        Assert.False(selected.CheckAccesses);
    }

    [Fact]
    public void TheRegisteredTypesDecideTheSnapshot()
    {
        var snapshots = new RecordingSnapshots();
        var settings = EmissionFixtures.Settings() with { StartupSnapshot = StartupSnapshotPolicy.WorthwhileRuntimeSetup };

        var selected = new EmissionPolicySelector(snapshots).Select(Request with { RegisteredTypeCount = 42 }, settings);

        Assert.True(selected.SnapshotStartup);
        Assert.Equal([(StartupSnapshotPolicy.WorthwhileRuntimeSetup, 42)], snapshots.Asked);
        Assert.Throws<ArgumentNullException>(() => new EmissionPolicySelector(null!));
    }

    private sealed class RecordingSnapshots : IStartupSnapshotSelector
    {
        public List<(StartupSnapshotPolicy, int)> Asked { get; } = [];

        public bool Selects(StartupSnapshotPolicy policy, int registeredTypes)
        {
            Asked.Add((policy, registeredTypes));
            return true;
        }
    }

    private static WasmEmissionRequest Select(WasmOptimizationSettings settings) =>
        new EmissionPolicySelector(new StartupSnapshotSelector()).Select(Request, settings);

    private static bool[] Choices(WasmEmissionRequest request) =>
    [
        request.EnableAddressTakenAggregatePromotion, request.EnableAggregateReferenceLanes, request.EnableArrayMetadataCaching,
        request.HoistArrayNullChecks, request.EliminateArrayStoreChecks, request.EnableScalarCallPreservation,
        request.InlineSmallBlockOperations, request.InlineArrayData, request.InlineObjectAllocation, request.InlineMulticastDispatch,
        request.FoldImplicitThrows, request.OutlineSuspendPaths, request.RelaxedSimd, request.SnapshotStartup,
    ];
}
