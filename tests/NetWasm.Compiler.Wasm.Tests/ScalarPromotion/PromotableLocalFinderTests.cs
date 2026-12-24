// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;
using static NetWasm.Compiler.Wasm.Tests.ScalarPromotion.PromotionFixture;

namespace NetWasm.Compiler.Wasm.Tests.ScalarPromotion;

public sealed class PromotableLocalFinderTests
{
    private static Dictionary<int, CliTypeIdentity> Find(StructuredMethod method) =>
        new PromotableLocalFinder().Find(method);

    [Theory]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.I8)]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    [InlineData(CliValueKind.NativeInt)]
    public void ALocalOfARegisterKindWhoseAddressIsTakenIsPromotable(CliValueKind kind)
    {
        var fixture = new PromotionFixture();
        var local = CliTypeIdentity.Primitive("local", kind);
        var method = fixture.Method([local], Step(LocalAddress(0, 0)));

        Assert.Same(local, Assert.Single(Find(method)).Value);
    }

    [Fact]
    public void ALocalOfAnotherKindIsNot()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.ByRefInt32], Step(LocalAddress(0, 0)));

        Assert.Empty(Find(method));
    }

    [Fact]
    public void ALocalThatIsNotThereIsNot()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 3)), Step(LocalAddress(1, -1), CliValueKind.ManagedAddress));

        Assert.Empty(Find(method));
    }

    [Fact]
    public void ALocalWhoseAddressIsNeverTakenIsNot()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32], Step(Instruction(0, CilOperation.Nop)));

        Assert.Empty(Find(method));
    }

    [Fact]
    public void AnAddressTakenWhereNothingCanReachIsNotCounted()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 0)), Step(Instruction(1, CilOperation.Pop), CliValueKind.ManagedAddress));
        method = method with { InstructionEntryStacks = method.InstructionEntryStacks.Remove(0) };

        Assert.Empty(Find(method));
    }

    [Fact]
    public void ALocalWhoseAddressIsTakenTwiceIsFoundOnceAmongTheOthers()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method(
            [fixture.Int32, CliTypeIdentity.Primitive("i8", CliValueKind.I8)],
            Step(LocalAddress(0, 1)),
            Step(Instruction(1, CilOperation.Pop), CliValueKind.ManagedAddress),
            Step(LocalAddress(2, 1)),
            Step(LocalAddress(3, 0), CliValueKind.ManagedAddress));

        Assert.Equal([1, 0], Find(method).Keys);
    }
}
