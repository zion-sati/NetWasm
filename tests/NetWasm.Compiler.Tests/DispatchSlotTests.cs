// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A slot use keeps the hash it was made with: slot uses made from different copies of the method's name are equal and
// hash alike, and the operation and the method each tell them apart.
public sealed class DispatchSlotTests
{
    private const string Method = "[Program]Shape::0x06000001";

    [Fact]
    public void SlotUsesOfOneMethodAreEqualWhicheverCopyOfTheNameMadeThem()
    {
        var left = new DispatchSlot(CilOperation.CallVirtual, Method);
        var right = new DispatchSlot(CilOperation.CallVirtual, new string(Method.AsSpan()));

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.True(left == right);
    }

    [Fact]
    public void TheOperationAndTheMethodTellSlotUsesApart()
    {
        var slot = new DispatchSlot(CilOperation.CallVirtual, Method);

        Assert.NotEqual(slot, new DispatchSlot(CilOperation.LoadVirtualFunction, Method));
        Assert.NotEqual(slot, new DispatchSlot(CilOperation.CallVirtual, "[Program]Shape::0x06000002"));
    }
}
