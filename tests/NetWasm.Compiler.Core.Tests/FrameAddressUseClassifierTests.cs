// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// An address taken by ldfld or ldobj is read through, by pop dropped, by initobj or as a store's target (beneath the
// value) written through, by dup or ldflda carried on; a store of the address itself, a call and anything else let it
// escape.
public sealed class FrameAddressUseClassifierTests
{
    [Theory]
    [InlineData(CilOperation.LoadField, 1, FrameAddressUse.Reads)]
    [InlineData(CilOperation.LoadObject, 1, FrameAddressUse.Reads)]
    [InlineData(CilOperation.Pop, 1, FrameAddressUse.Drops)]
    [InlineData(CilOperation.InitializeObject, 1, FrameAddressUse.Writes)]
    [InlineData(CilOperation.StoreField, 2, FrameAddressUse.Writes)]
    [InlineData(CilOperation.StoreObject, 2, FrameAddressUse.Writes)]
    [InlineData(CilOperation.StoreField, 1, FrameAddressUse.Escapes)]
    [InlineData(CilOperation.StoreObject, 1, FrameAddressUse.Escapes)]
    [InlineData(CilOperation.Duplicate, 1, FrameAddressUse.Derives)]
    [InlineData(CilOperation.LoadFieldAddress, 1, FrameAddressUse.Derives)]
    [InlineData(CilOperation.Call, 1, FrameAddressUse.Escapes)]
    [InlineData(CilOperation.StoreLocal, 1, FrameAddressUse.Escapes)]
    [InlineData(CilOperation.CopyObject, 2, FrameAddressUse.Escapes)]
    public void EachConsumerHasOneUse(CilOperation operation, int depth, FrameAddressUse use) =>
        Assert.Equal(use, new FrameAddressUseClassifier().Classify(new CilInstruction(0, 1, operation, new CilOperand.None()), depth));

    [Fact]
    public void RequiresTheConsumer() =>
        Assert.Throws<ArgumentNullException>(() => new FrameAddressUseClassifier().Classify(null!, 1));
}
