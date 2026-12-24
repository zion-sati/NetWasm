// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// The offset, in elements, is scaled by the element size and added to the address on the stack, at the target's address width.
public sealed class ScaledOffsetEmitterTests
{
    [Fact]
    public void AddsTheScaledOffsetOnWasm32()
    {
        var writer = new RecordingInstructionWriter();

        new ScaledOffsetEmitter(new RecordingLayoutProvider(), new MarkingAddresses()).Emit(writer, 12, 8);

        Assert.Equal([Get(12), I32(8), Op(WasmOpcodes.I32Multiply), Address(AddressOperation.Add)], Written(writer));
    }

    [Fact]
    public void WidensTheOffsetAndScalesAtAddressWidthOnWasm64()
    {
        var writer = new RecordingInstructionWriter();

        new ScaledOffsetEmitter(new RecordingLayoutProvider(WasmTargetLayout.Wasm64), new MarkingAddresses()).Emit(writer, 12, 8);

        Assert.Equal(
            [Get(12), Op(WasmOpcodes.I64ExtendI32Unsigned), I32(8), Op(WasmOpcodes.I64Multiply), Address(AddressOperation.Add)],
            Written(writer));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ScaledOffsetEmitter(null!, new MarkingAddresses()));
        Assert.Throws<ArgumentNullException>(() => new ScaledOffsetEmitter(new RecordingLayoutProvider(), null!));
    }
}
