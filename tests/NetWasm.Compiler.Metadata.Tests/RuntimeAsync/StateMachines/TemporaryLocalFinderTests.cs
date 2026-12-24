// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class TemporaryLocalFinderTests
{
    private static bool[] Find(params (CilOperation, CilOperand?)[] steps) =>
        new TemporaryLocalFinder().Find(Body(steps) with { LocalSignatureTypes = [Integer, Integer] });

    [Fact]
    public void ALocalStoredAndAddressedRightAfterIsATemporary() =>
        Assert.Equal([true, true], Find((CilOperation.StoreLocal, Slot(0)), (CilOperation.LoadLocalAddress, Slot(0)),
            (CilOperation.StoreLocal, Slot(0)), (CilOperation.LoadLocalAddress, Slot(0))));

    // A load, a store or an address on its own, and a pair of two locals; a local the body does not declare is ignored.
    [Fact]
    public void AnyOtherUseMakesItNone()
    {
        Assert.Equal([false, true], Find((CilOperation.LoadLocal, Slot(0)), (CilOperation.LoadLocal, Slot(9))));
        Assert.Equal([false, true], Find((CilOperation.StoreLocal, Slot(0))));
        Assert.Equal([false, true], Find((CilOperation.StoreLocal, Slot(0)), (CilOperation.Nop, None)));
        Assert.Equal([false, true], Find((CilOperation.LoadLocalAddress, Slot(0))));
        Assert.Equal([false, true], Find((CilOperation.Nop, None), (CilOperation.LoadLocalAddress, Slot(0))));
        Assert.Equal([false, false], Find((CilOperation.StoreLocal, Slot(0)), (CilOperation.LoadLocalAddress, Slot(1))));
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>("body", () => new TemporaryLocalFinder().Find(null!));
}
