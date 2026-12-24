// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// The build calls this function once: it tells the runtime that no host is there, runs its setup, then clears what only
// setup read.
public sealed class StartupSnapshotFunctionEmitterTests
{
    private static readonly RuntimeImportSelection Snapshots = new(
        WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeStartupSnapshot: true);

    [Fact]
    public void BeginsTheSnapshotThenRunsTheStateInitializer()
    {
        var begin = Begin();

        Assert.Equal<byte>(
            [0, WasmOpcodes.Call, begin, WasmOpcodes.Call, 0xac, 0x02, WasmOpcodes.End],
            Emit(WasmTargetLayout.Wasm32));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ClearsTheMemoryOnlySetupReads(WasmTarget target)
    {
        var address = target == WasmTarget.Wasm64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant;

        Assert.Equal<byte>(
            [0, WasmOpcodes.Call, Begin(), WasmOpcodes.Call, 0xac, 0x02,
                address, 0, WasmOpcodes.I32Constant, 0, address, 32, WasmOpcodes.Prefixed, WasmOpcodes.MemoryFill, 0,
                address, 40, WasmOpcodes.I32Constant, 0, address, 8, WasmOpcodes.Prefixed, WasmOpcodes.MemoryFill, 0,
                WasmOpcodes.End],
            Emit(WasmTargetLayout.For(target), new(0, 32), new(40, 8)));
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndANegativeIndex()
    {
        var (data, imports, writers) = (new Data([]), WasmRuntimeImports.CreateCatalog(), new GeneratedFunctionWriterFactory());
        var addresses = new AddressInstructionEmitter(new RecordingLayoutProvider(WasmTargetLayout.Wasm32));

        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotFunctionEmitter(null!, imports, addresses, writers));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotFunctionEmitter(data, null!, addresses, writers));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotFunctionEmitter(data, imports, null!, writers));
        Assert.Throws<ArgumentNullException>(() => new StartupSnapshotFunctionEmitter(data, imports, addresses, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StartupSnapshotFunctionEmitter(data, imports, addresses, writers).Emit(-1, Snapshots));
    }

    private static byte Begin()
    {
        var begin = WasmRuntimeImports.CreateCatalog().Resolve(RuntimeImportSymbol.StartupSnapshotBegin, Snapshots);
        Assert.InRange(begin, 0, 127);
        return (byte)begin;
    }

    private static byte[] Emit(WasmTargetLayout target, params ImmutableArray<MemoryRegion> regions) =>
        new StartupSnapshotFunctionEmitter(
            new Data(regions), WasmRuntimeImports.CreateCatalog(),
            new AddressInstructionEmitter(new RecordingLayoutProvider(target)), new GeneratedFunctionWriterFactory())
            .Emit(300, Snapshots);

    private sealed class Data(ImmutableArray<MemoryRegion> regions) : IStaticDataLayout
    {
        public ImmutableArray<MemoryRegion> SetupOnlyMemory => regions;
        public int StaticDataEnd => 0;
        public int StaticRootTableAddress => 0;
        public ImmutableArray<DataSegment> DataSegments => [];
        public StringLayout GetStringLayout(string value) => throw new InvalidOperationException();
    }
}
