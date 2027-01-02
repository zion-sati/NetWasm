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

    // Five getters are the first that a br_table serves in fewer bytes. The blocks are, from the inside, one for each
    // getter in the order of the tags, one for the tags without a getter, and the one whose value is the exception.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManyGettersShareOneTable(bool wasm64)
    {
        var getters = new Dictionary<int, int>
        {
            [RuntimeExceptionGetters.Tag(ManagedExceptionKind.DispatchMiss)] = 54,
            [RuntimeExceptionGetters.Tag(ManagedExceptionKind.OutOfMemory)] = 53,
            [RuntimeExceptionGetters.Tag(ManagedExceptionKind.DivideByZero)] = 52,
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
                WasmOpcodes.Block, (byte)(wasm64 ? WasmValueType.I64 : WasmValueType.I32),
                .. Enumerable.Repeat<byte[]>([WasmOpcodes.Block, WasmOpcodes.EmptyBlockType], 6).SelectMany(static block => block),
                WasmOpcodes.LocalGet, 0,
                .. wasm64 ? (byte[])[WasmOpcodes.I32WrapI64] : [],
                // Tags 0 to 15, then the default, which is not reached.
                WasmOpcodes.BranchTable, 16, 5, 0, 1, 2, 5, 5, 3, 5, 5, 5, 5, 5, 5, 5, 5, 4, 5,
                WasmOpcodes.End, WasmOpcodes.Call, 50, WasmOpcodes.Branch, 5,
                WasmOpcodes.End, WasmOpcodes.Call, 51, WasmOpcodes.Branch, 4,
                WasmOpcodes.End, WasmOpcodes.Call, 52, WasmOpcodes.Branch, 3,
                WasmOpcodes.End, WasmOpcodes.Call, 53, WasmOpcodes.Branch, 2,
                WasmOpcodes.End, WasmOpcodes.Call, 54, WasmOpcodes.Unreachable,
                WasmOpcodes.End, WasmOpcodes.Unreachable,
                WasmOpcodes.End, WasmOpcodes.LocalSet, 0,
                WasmOpcodes.End,
            ],
            lease.Snapshots.Read());
    }

    // One getter fewer is compared one by one, and the table is no larger than the comparisons it replaces.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATableIsUsedOnlyWhereItIsNoLarger(bool wasm64)
    {
        byte[] Body(int count)
        {
            var lease = new GeneratedFunctionWriterFactory().Create();
            Create(wasm64).Emit(lease.Instructions, Enumerable.Range(RuntimeExceptionGetters.TagLimit - count, count).ToDictionary(static tag => tag, static _ => 200));
            return lease.Snapshots.Read();
        }
        // After the ten bytes of the range check: four getters load the tag to compare it, five open the table's blocks.
        Assert.Equal(WasmOpcodes.LocalGet, Body(4)[10]);
        Assert.Equal(WasmOpcodes.Block, Body(5)[10]);
        // What one more comparison adds: from three getters to four.
        var comparison = Body(4).Length - Body(3).Length;

        for (var count = 5; count < RuntimeExceptionGetters.TagLimit; count++)
        {
            Assert.InRange(Body(count).Length, 1, Body(4).Length + (count - 4) * comparison);
        }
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
