// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;
using static NetWasm.Compiler.Wasm.Tests.ScalarPromotion.PromotionFixture;

namespace NetWasm.Compiler.Wasm.Tests.ScalarPromotion;

public sealed class PromotionPlanAssemblerTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private static AddressOriginScan Scan(params int[] promoted) =>
        new(promoted.ToDictionary(static local => local, static _ => Int32));

    private static PendingCallSynchronization Calls(int[] locals, int[] reloads)
    {
        var synchronization = new PendingCallSynchronization();
        synchronization.Locals.UnionWith(locals);
        synchronization.Reloads.UnionWith(reloads);
        return synchronization;
    }

    [Fact]
    public void WhenEveryLocalWasRejectedThereIsNothingToPlan()
    {
        var scan = Scan(0, 1);
        scan.Rejected.UnionWith([0, 1]);
        scan.Synchronizations[3] = Calls([0], []);

        Assert.Same(AddressTakenScalarPromotionPlan.Empty, new PromotionPlanAssembler().Assemble(scan));
    }

    [Fact]
    public void ARejectedLocalIsDroppedFromTheLocalsAndFromEveryCall()
    {
        var scan = Scan(2, 0, 1);
        scan.Rejected.Add(1);
        scan.Synchronizations[3] = Calls([2, 1, 0], [1, 0]);

        var plan = new PromotionPlanAssembler().Assemble(scan);

        Assert.Equal([0, 2], plan.PromotedLocals.Keys);
        Assert.Equal([0, 2], plan.CallSynchronizations[3].LocalIndices);
        Assert.Equal([0], plan.CallSynchronizations[3].ReloadLocalIndices);
    }

    [Fact]
    public void ACallLeftWithNoPromotedLocalNeedsNoSynchronization()
    {
        var scan = Scan(0, 1);
        scan.Rejected.Add(1);
        scan.Synchronizations[3] = Calls([1], [1]);
        scan.Synchronizations[5] = Calls([0], []);

        var plan = new PromotionPlanAssembler().Assemble(scan);

        Assert.Equal([5], plan.CallSynchronizations.Keys);
        Assert.Empty(plan.CallSynchronizations[5].ReloadLocalIndices);
    }

    [Fact]
    public void ALocalNoCallSynchronizesIsStillPlanned()
    {
        var plan = new PromotionPlanAssembler().Assemble(Scan(4));

        Assert.Equal([4], plan.PromotedLocals.Keys);
        Assert.Empty(plan.CallSynchronizations);
    }

    [Fact]
    public void ThePromotedLocalsKeepTheirTypes()
    {
        var plan = new PromotionPlanAssembler().Assemble(Scan(0));

        Assert.Same(Int32, plan.PromotedLocals[0]);
    }

    [Fact]
    public void AScanNeedsItsPromotedLocals() =>
        Assert.Throws<ArgumentNullException>(() => new AddressOriginScan(null!));
}
