// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// Which stores need no record, over the values followed on the stack (Y young, N null, O another value, top last).
public sealed class YoungStoreProverTests
{
    private readonly YoungStoreProver _prover = new();

    [Theory]
    [InlineData(CilOperation.StoreField, "YO", true)]
    [InlineData(CilOperation.StoreField, "ON", true)]
    [InlineData(CilOperation.StoreField, "OO", false)]
    [InlineData(CilOperation.StoreField, "YN", true)]
    [InlineData(CilOperation.StoreField, "N", false)]
    [InlineData(CilOperation.StoreField, "", false)]
    [InlineData(CilOperation.StoreArrayElement, "YOO", true)]
    [InlineData(CilOperation.StoreArrayElement, "OON", true)]
    [InlineData(CilOperation.StoreArrayElement, "OOO", false)]
    [InlineData(CilOperation.StoreArrayElement, "YN", false)]
    [InlineData(CilOperation.StoreArrayElementReference, "YOO", true)]
    [InlineData(CilOperation.StoreArrayElementReference, "OON", true)]
    [InlineData(CilOperation.StoreArrayElementReference, "OOO", false)]
    [InlineData(CilOperation.StoreObject, "ON", true)]
    [InlineData(CilOperation.StoreObject, "OO", false)]
    [InlineData(CilOperation.StoreObject, "YO", false)]
    [InlineData(CilOperation.StoreObject, "N", false)]
    [InlineData(CilOperation.StoreRectangularArrayElement, "ON", true)]
    [InlineData(CilOperation.StoreRectangularArrayElement, "YO", false)]
    [InlineData(CilOperation.Nop, "YNN", false)]
    public void AStoreNeedsNoRecordIntoAYoungObjectOrOfNull(CilOperation operation, string stack, bool needsNone) =>
        Assert.Equal(needsNone, _prover.Prove(Instruction(operation), Stack(stack)));

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => _prover.Prove(null!, Stack("")));
        Assert.Throws<ArgumentNullException>(() => _prover.Prove(Instruction(CilOperation.Nop), null!));
    }
}
