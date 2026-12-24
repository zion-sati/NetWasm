// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Liveness;

public sealed class VariableTouchReaderTests
{
    private static string[] Read(CilMethodBody body) =>
        [.. new VariableTouchReader().Read(body, CilAddressUses.Compute(body, 2, _ => false)).ByPosition.Select(touches =>
            touches is null ? "" : string.Join(" ", touches.Select(touch => (touch.Reads ? "read " : "write ") + touch.Variable)))];

    // Two locals, so argument 1 is variable 3.
    [Fact]
    public void ALoadReadsAndAStoreWrites() =>
        Assert.Equal(["read 1", "write 0", "read 3", "write 2", ""], Read(Body((CilOperation.LoadLocal, Slot(1)), (CilOperation.StoreLocal, Slot(0)),
            (CilOperation.LoadArgument, Slot(1)), (CilOperation.StoreArgument, Slot(0)), (CilOperation.Return, None))
            with
        { Locals = [CliValueKind.I4, CliValueKind.I4] }));

    // An initobj writes what its address names, and a load through an address reads it where the address is taken.
    [Fact]
    public void AnAddressTheNextInstructionConsumesIsReadOrWritten()
    {
        var type = new CilOperand.TypeIdentity(Struct("Point"));
        Assert.Equal(["", "write 1", "", "write 3", "read 0", "", "", "read 2", "", "", ""], Read(Body(
            (CilOperation.LoadLocalAddress, Slot(1)), (CilOperation.InitializeObject, type),
            (CilOperation.LoadArgumentAddress, Slot(1)), (CilOperation.InitializeObject, type),
            (CilOperation.LoadLocalAddress, Slot(0)), (CilOperation.LoadObject, type), (CilOperation.Pop, None),
            (CilOperation.LoadArgumentAddress, Slot(0)), (CilOperation.LoadObject, type), (CilOperation.Pop, None),
            (CilOperation.Return, None)) with
        { Locals = [CliValueKind.ValueType, CliValueKind.ValueType] }));
    }

    [Fact]
    public void ABodyAndItsAddressesAreRequired()
    {
        var body = Body((CilOperation.Return, None));
        Assert.Throws<ArgumentNullException>("body", () => new VariableTouchReader().Read(null!, CilAddressUses.Compute(body, 0, _ => false)));
        Assert.Throws<ArgumentNullException>("addresses", () => new VariableTouchReader().Read(body, null!));
    }
}
