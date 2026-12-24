// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ProducedValueCounterTests
{
    [Theory]
    [InlineData(CilOperation.Call, true)]
    [InlineData(CilOperation.CallVirtual, false)]
    public void ACallLeavesItsResult(CilOperation operation, bool instance)
    {
        foreach (var (type, count) in new[] { (ByRefFixtures.Void, 0), (ByRefFixtures.Int, 1) })
        {
            var method = ByRefFixtures.Method(2, type);
            CilOperand operand = instance ? new CilOperand.MethodInstance(ByRefFixtures.Instance(method)) : ByRefFixtures.Entity(method);

            Assert.Equal(count, new ProducedValueCounter(new Methods(method)).Count(ByRefFixtures.I(0, operation, operand)));
        }
    }

    [Fact]
    public void AnIndirectCallLeavesItsSitesResult()
    {
        var counter = new ProducedValueCounter(new Methods());

        Assert.Equal(0, counter.Count(ByRefFixtures.I(0, CilOperation.CallIndirect, new CilOperand.CallSite(new(ByRefFixtures.Void, [])))));
        Assert.Equal(1, counter.Count(ByRefFixtures.I(0, CilOperation.CallIndirect, new CilOperand.CallSite(new(ByRefFixtures.Int, [])))));
    }

    [Theory]
    [InlineData(CilOperation.StoreField, 0)]
    [InlineData(CilOperation.Return, 0)]
    [InlineData(CilOperation.Branch, 0)]
    [InlineData(CilOperation.LoadArgument, 1)]
    [InlineData(CilOperation.Duplicate, 1)]
    [InlineData(CilOperation.NewObject, 1)]
    public void AnotherInstructionLeavesWhatItsOperationDoes(CilOperation operation, int count) =>
        Assert.Equal(count, new ProducedValueCounter(new Methods()).Count(ByRefFixtures.I(0, operation)));

    [Fact]
    public void RejectsMissingMethods() => Assert.Throws<ArgumentNullException>(() => new ProducedValueCounter(null!));
}
