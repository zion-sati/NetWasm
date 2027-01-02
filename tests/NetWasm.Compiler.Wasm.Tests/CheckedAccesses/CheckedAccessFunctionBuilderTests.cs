// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CheckedAccesses;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Tests.CheckedAccesses;

// What the functions do is MemoryAccessInstrumenterTests' to run; memory.init needs a passive data segment, which no
// module the compiler builds has, so its function is read here.
public sealed class CheckedAccessFunctionBuilderTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnInitializationChecksItsDestination(WasmTarget target)
    {
        var function = Builder(target).Build(
            new(0xFC08, MemoryAccessKind.Initialize, 0, CliValueKind.Void, CliValueKind.Void, Segment: 200), checkFunction: 9);

        Assert.Equal("managed.checked.fc08.segment200", function.Name);
        Assert.Equal([CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4], function.Type.Parameters.ToArray());
        // The length is 32 bits wide whatever the memory is.
        byte[] length = target == WasmTarget.Wasm64 ? [0x20, 2, 0xAD] : [0x20, 2];
        Assert.Equal([0, 0x20, 0, .. length, 0x10, 9, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 8, 0xC8, 1, 0, 0x0B], function.Body);
    }

    [Fact]
    public void AKindItDoesNotKnowIsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Builder(WasmTarget.Wasm32).Build(
            new(0x28, (MemoryAccessKind)99, 4, CliValueKind.Void, CliValueKind.I4), 0));

    [Fact]
    public void NeedsItsInputs()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        Assert.Throws<ArgumentNullException>(() => new CheckedAccessFunctionBuilder(null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new CheckedAccessFunctionBuilder(new GeneratedFunctionWriterFactory(), null!));
    }

    private static CheckedAccessFunctionBuilder Builder(WasmTarget target) => new(new GeneratedFunctionWriterFactory(),
        new RecordingLayoutProvider(target == WasmTarget.Wasm64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32));
}
