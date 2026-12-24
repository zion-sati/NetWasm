// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class StackStorageLocalsTests
{
    private static readonly StackStorageType First = new(null, true);
    private static readonly StackStorageType Second = new(null, false);

    [Fact]
    public void EveryLocalIsItsOwnSlot()
    {
        var locals = new StackStorageLocals([First, Second]);

        Assert.Equal(2, locals.Length);
        Assert.Equal(First, locals[0]);
        Assert.Equal(Second, locals[1]);
    }

    [Fact]
    public void ALocalWithoutASlotAddressesNoStorage()
    {
        var locals = new StackStorageLocals([-1, 0], [First]);

        Assert.Equal(2, locals.Length);
        Assert.Equal(new StackStorageType(null, false), locals[0]);
        Assert.Equal(First, locals[1]);
    }
}
