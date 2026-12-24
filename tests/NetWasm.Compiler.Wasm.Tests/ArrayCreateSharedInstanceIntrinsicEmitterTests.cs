// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ArrayCreateSharedInstanceIntrinsicEmitterTests
{
    private const int ElementId = 33;
    private const int Bounds = 512;
    private const int Allocated = 3000;
    private const int VectorId = 81;
    private const int BoundedVectorId = 82;
    private const int MatrixId = 83;

    [Theory]
    [InlineData(1, false, RuntimeImportSymbol.AllocateReferenceArray, new[] { 12, VectorId, ElementId })]
    [InlineData(1, true, RuntimeImportSymbol.AllocateBoundedRectangularArray, new[] { 1, Bounds, BoundedVectorId, ElementId, 0, 1 })]
    [InlineData(2, false, RuntimeImportSymbol.AllocateRectangularArray, new[] { 2, Bounds, MatrixId, ElementId, 0, 1 })]
    [InlineData(2, true, RuntimeImportSymbol.AllocateBoundedRectangularArray, new[] { 2, Bounds, MatrixId, ElementId, 0, 1 })]
    internal void AllocatesTheArrayOfTheRank(int rank, bool bounded, RuntimeImportSymbol import, int[] arguments)
    {
        var (run, calls, result) = Run(rank, bounded, Allocated);

        Assert.False(run.Stopped);
        Assert.Equal(Allocated, result);
        var call = Assert.Single(calls);
        Assert.Equal(import, call.Import);
        Assert.Equal(arguments, call.Arguments);
    }

    // The program allocates no shared array of the rank, so there is none to make.
    [Fact]
    public void ARankWithoutASharedArrayIsNull()
    {
        var (run, calls, result) = Run(3, bounded: false, Allocated);

        Assert.False(run.Stopped);
        Assert.Equal(0, result);
        Assert.Empty(calls);
    }

    [Fact]
    public void AVectorThatCannotBeAllocatedIsOutOfMemory()
    {
        var (run, calls, _) = Run(1, bounded: false, 0);

        Assert.True(run.Stopped);
        Assert.Equal([(int)ManagedExceptionKind.OutOfMemory], calls[^1].Arguments);
    }

    // The allocator names the failure at the bounds address.
    [Fact]
    public void ARectangularArrayThatCannotBeAllocatedThrowsTheFailureAtItsBounds()
    {
        var (run, calls, _) = Run(2, bounded: true, 0);

        Assert.True(run.Stopped);
        Assert.Equal([Bounds], calls[^1].Arguments);
    }

    private static (WasmEvaluator Run, List<(RuntimeImportSymbol? Import, int[] Arguments)> Calls, int Result) Run(
        int rank, bool bounded, int allocated)
    {
        var element = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
        var vector = CliTypeIdentity.SzArray(element);
        var boundedVector = CliTypeIdentity.Array(element, 1);
        var matrix = CliTypeIdentity.Array(element, 2);
        var layout = new RecordingLayoutProvider
        {
            TypeIds = new Dictionary<string, int>
            {
                [vector.CanonicalName] = VectorId,
                [boundedVector.CanonicalName] = BoundedVectorId,
                [matrix.CanonicalName] = MatrixId,
            },
        };
        var imports = WasmRuntimeImports.CreateCatalog();
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayElementType,
            [CliValueKind.I4, CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I4]);
        var instruction = request.Call.Instruction;
        var target = instruction.Target;
        target = target with
        {
            SharedArrays = new([vector, boundedVector, matrix], request.Method),
            RuntimeImportSelection = target.RuntimeImportSelection with { IncludeSharedArrays = true },
        };
        request = request with { Call = request.Call with { Instruction = instruction with { Target = target } } };
        var published = 0;
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var failures = new BoundsFailure();

        new ArrayCreateSharedInstanceIntrinsicEmitter(layout, imports, new RecordingRootPublicationEmitter(_ => published++),
            new AddressInstructionEmitter(layout), new ThrowingCall(), failures).Emit(request, writer);

        Assert.Equal(1, published);
        var selection = target.RuntimeImportSelection;
        var allocators = new Dictionary<uint, (RuntimeImportSymbol Import, int Arguments)>
        {
            [(uint)imports.Resolve(RuntimeImportSymbol.AllocateReferenceArray, selection)] = (RuntimeImportSymbol.AllocateReferenceArray, 3),
            [(uint)imports.Resolve(RuntimeImportSymbol.AllocateRectangularArray, selection)] = (RuntimeImportSymbol.AllocateRectangularArray, 6),
            [(uint)imports.Resolve(RuntimeImportSymbol.AllocateBoundedRectangularArray, selection)] =
                (RuntimeImportSymbol.AllocateBoundedRectangularArray, 6),
        };
        var calls = new List<(RuntimeImportSymbol?, int[])>();
        var run = new WasmEvaluator(writer.ToInstructions())
        {
            Call = (function, run) =>
            {
                if (function is ThrowingCall.Function or BoundsFailure.Function)
                {
                    calls.Add((null, [run.PopI32()]));
                    return;
                }
                var (import, count) = allocators[function];
                calls.Add((import, [.. Enumerable.Range(0, count).Select(_ => run.PopI32()).Reverse()]));
                run.PushI32(allocated);
            },
        };
        run.Write32(Bounds, 12);
        run.SetI32(request.Local(0, CliValueKind.I4), ElementId);
        run.SetI32(request.Local(1, CliValueKind.I4), rank);
        run.SetAddress(request.Local(2, CliValueKind.NativeInt), Bounds);
        run.SetI32(request.Local(3, CliValueKind.I4), bounded ? 1 : 0);
        run.Run();
        return (run, calls, run.I32(request.Local(0, CliValueKind.ManagedReference)));
    }

    // Takes the address of the failure, whose exceptions are the allocator's failures in order.
    private sealed class BoundsFailure : IRectangularArrayFailureEmitter
    {
        public const uint Function = 9001;

        public void Emit(IWasmInstructionWriter code, Action shapeAddress, IReadOnlyList<ManagedExceptionKind> kinds,
            OptionalFunctionIndex throwFunctionIndex)
        {
            Assert.Equal([ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange], kinds);
            shapeAddress();
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(Function)));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        }
    }
}
