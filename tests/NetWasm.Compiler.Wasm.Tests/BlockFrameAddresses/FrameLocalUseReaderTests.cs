// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.BlockFrameAddresses;

public sealed class FrameLocalUseReaderTests
{
    private readonly FrameLocalUseReader _reader = new();

    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.LoadLocalAddress)]
    public void AnInstructionThatNamesALocalUsesIt(CilOperation operation) =>
        Assert.Equal([3], _reader.Read(I(10, operation, new CilOperand.Index(3)), Layout()));

    [Fact]
    public void AnArgumentsInstructionUsesNoLocal() =>
        Assert.Empty(_reader.Read(I(10, CilOperation.LoadArgumentAddress, new CilOperand.Index(3)), Layout()));

    // Only at the call itself: the lanes are stored to the frame before it and reloaded after it.
    [Fact]
    public void ACallUsesTheLocalsItStoresAndReloads()
    {
        var layout = Layout() with
        {
            AddressTakenAggregatePromotions = new([], [],
                ImmutableDictionary<int, AddressTakenAggregateCallSynchronization>.Empty.Add(10, new([1, 2], [2, 4]))),
        };

        Assert.Equal([1, 2, 2, 4], _reader.Read(I(10, CilOperation.Nop), layout));
        Assert.Empty(_reader.Read(I(11, CilOperation.Nop), layout));
    }

    [Fact]
    public void MissingInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, Layout()));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(I(10, CilOperation.Nop), null!));
    }
}
