// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ExceptionGetterDispatchEmitterTests
{
    // The tag is the function's argument: tag - 1 < TagLimit - 1 takes the tags and no object, each getter's call
    // replaces the tag with the exception (or traps after the stop it reports), and an argument that is no tag falls
    // through to the end.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacesTagsWithTheirGettersExceptionsAndTrapsAfterAStopsReport(bool wasm64)
    {
        var getters = new Dictionary<int, int>
        {
            [RuntimeExceptionGetters.Tag(ManagedExceptionKind.DispatchMiss)] = 52,
            [RuntimeExceptionGetters.Tag(ManagedExceptionKind.IndexOutOfRange)] = 51,
            [RuntimeExceptionGetters.Tag(ManagedExceptionKind.NullReference)] = 50,
        };
        var lease = new GeneratedFunctionWriterFactory().Create();

        Create(wasm64).Emit(lease.Instructions, getters);

        byte constant = wasm64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant;
        Assert.Equal(
            [
                WasmOpcodes.LocalGet, 0, constant, 1, wasm64 ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract,
                constant, RuntimeExceptionGetters.TagLimit - 1,
                wasm64 ? WasmOpcodes.I64LessThanUnsigned : WasmOpcodes.I32LessThanUnsigned,
                WasmOpcodes.If, WasmOpcodes.EmptyBlockType,
                WasmOpcodes.LocalGet, 0, constant, (byte)RuntimeExceptionGetters.Tag(ManagedExceptionKind.NullReference),
                wasm64 ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal, WasmOpcodes.If, WasmOpcodes.EmptyBlockType,
                WasmOpcodes.Call, 50, WasmOpcodes.LocalSet, 0, WasmOpcodes.Branch, 1, WasmOpcodes.End,
                WasmOpcodes.LocalGet, 0, constant, (byte)RuntimeExceptionGetters.Tag(ManagedExceptionKind.IndexOutOfRange),
                wasm64 ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal, WasmOpcodes.If, WasmOpcodes.EmptyBlockType,
                WasmOpcodes.Call, 51, WasmOpcodes.LocalSet, 0, WasmOpcodes.Branch, 1, WasmOpcodes.End,
                WasmOpcodes.LocalGet, 0, constant, (byte)RuntimeExceptionGetters.Tag(ManagedExceptionKind.DispatchMiss),
                wasm64 ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal, WasmOpcodes.If, WasmOpcodes.EmptyBlockType,
                WasmOpcodes.Call, 52, WasmOpcodes.Unreachable, WasmOpcodes.End,
                WasmOpcodes.Unreachable, WasmOpcodes.End,
            ],
            lease.Snapshots.Read());
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var lease = new GeneratedFunctionWriterFactory().Create();

        Assert.Throws<ArgumentNullException>(() => new ExceptionGetterDispatchEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => Create(false).Emit(null!, new Dictionary<int, int>()));
        Assert.Throws<ArgumentNullException>(() => Create(false).Emit(lease.Instructions, null!));
    }

    private static IExceptionGetterDispatchEmitter Create(bool wasm64) =>
        Assert.IsAssignableFrom<IExceptionGetterDispatchEmitter>(new ExceptionGetterDispatchEmitter(
            new RecordingLayoutProvider(wasm64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32)));
}
