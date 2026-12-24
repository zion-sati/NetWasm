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

// The array's data pointer is read at the target's reference width.
public sealed class ArrayDataPointerEmitterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadsTheDataPointerFromTheArray(bool memory64)
    {
        var layouts = new RecordingLayoutProvider(memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32);
        var writer = new RecordingInstructionWriter();

        new ArrayDataPointerEmitter(layouts, layouts).Emit(writer, 10);

        Assert.Equal(
            [Get(10), memory64 ? Memory(WasmOpcodes.I64Load, 3, layouts.ArrayDataPointerOffset) : Memory(WasmOpcodes.I32Load, 2, layouts.ArrayDataPointerOffset)],
            Written(writer));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var layouts = new RecordingLayoutProvider();
        Assert.Throws<ArgumentNullException>(() => new ArrayDataPointerEmitter(null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new ArrayDataPointerEmitter(layouts, null!));
    }
}
