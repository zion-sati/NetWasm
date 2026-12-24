// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

namespace NetWasm.Compiler.Wasm.Tests.ScalarPromotion;

public sealed class AddressTakenScalarPromotionPlannerFactoryTests
{
    [Fact]
    public void ComposesAPlannerThatLeavesAMethodWithoutAddressesAlone()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32], PromotionFixture.Step(PromotionFixture.Instruction(0, NetWasm.Compiler.Core.CilOperation.Nop)));

        var plan = AddressTakenScalarPromotionPlannerFactory.Create().Plan(fixture.Request(
            method, fixture.Target(NetWasm.Compiler.Core.CliValueKind.Void, fixture.ByRefInt32), NetWasm.Compiler.Core.ManagedByRefMethodEffects.Empty));

        Assert.Empty(plan.PromotedLocals);
    }
}
