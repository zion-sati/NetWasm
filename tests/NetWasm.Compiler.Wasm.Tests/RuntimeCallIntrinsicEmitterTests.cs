// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

// Intrinsics that are one call of the runtime: which import, with which arguments, and where its result goes.
public sealed class RuntimeCallIntrinsicEmitterTests
{
    private static readonly RecordingLayoutProvider Layout = new();
    private static readonly RuntimeImportCatalog Imports = WasmRuntimeImports.CreateCatalog();

    // One request serves both type registry questions, so the second argument is there for either.
    [Theory]
    [InlineData(RuntimeIntrinsic.TypeIsAssignable, RuntimeImportSymbol.TypeIsAssignable, new[] { 11, 12 })]
    [InlineData(RuntimeIntrinsic.TypeBaseId, RuntimeImportSymbol.TypeBaseId, new[] { 11 })]
    internal void TypeRegistryAsksTheRuntime(RuntimeIntrinsic intrinsic, RuntimeImportSymbol import, int[] expected)
    {
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(intrinsic, [CliValueKind.I4, CliValueKind.I4]);
        var arguments = Array.Empty<int>();
        var run = Run(new TypeRegistryIntrinsicEmitter(Imports), request, (function, run) =>
        {
            Assert.Equal((uint)Imports.Resolve(import, request.Instruction.Target.RuntimeImportSelection), function);
            arguments = Pop(run, expected.Length);
            run.PushI32(77);
        }, 11, 12);

        Assert.Equal(expected, arguments);
        Assert.Equal(77, run.I32(request.Local(0, CliValueKind.I4)));
    }

    [Fact]
    public void StackTraceSymbolsAreRegisteredWithTheirTextAndLength()
    {
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.StackTraceRegisterSymbol,
            [CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I4]);
        request = request with
        {
            Call = request.Call with
            {
                Instruction = request.Instruction with
                {
                    Target = request.Instruction.Target with
                    {
                        RuntimeImportSelection = request.Instruction.Target.RuntimeImportSelection with { IncludeStackTrace = true },
                    },
                },
            },
        };
        var arguments = Array.Empty<int>();
        Run(new StackTraceRegisterSymbolIntrinsicEmitter(Imports), request, (function, run) =>
        {
            Assert.Equal((uint)Imports.Resolve(
                RuntimeImportSymbol.StackTraceRegisterSymbol, request.Instruction.Target.RuntimeImportSelection), function);
            arguments = Pop(run, 3);
        }, 5, 640, 9);

        Assert.Equal([5, 640, 9], arguments);
    }

    // A string of zero characters: the fill character, the length and String's type id.
    [Theory]
    [InlineData(3000)]
    [InlineData(0)]
    public void StringAllocationIsCheckedForRoom(int allocated)
    {
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayElementType, [CliValueKind.I4]);
        var arguments = Array.Empty<int>();
        int? thrown = null;
        var run = Run(new StringAllocateIntrinsicEmitter(Layout, Imports, new AddressInstructionEmitter(Layout), new ThrowingCall()),
            request, (function, run) =>
            {
                if (function == ThrowingCall.Function)
                {
                    thrown = run.PopI32();
                    return;
                }
                Assert.Equal((uint)Imports.Resolve(
                    RuntimeImportSymbol.AllocateString, request.Instruction.Target.RuntimeImportSelection), function);
                arguments = Pop(run, 3);
                run.PushI32(allocated);
            }, 21);

        Assert.Equal([0, 21, Layout.StringTypeId.Value], arguments);
        Assert.Equal(allocated == 0, run.Stopped);
        Assert.Equal(allocated == 0 ? (int)ManagedExceptionKind.OutOfMemory : null, thrown);
        Assert.Equal(allocated, run.I32(request.Local(0, CliValueKind.ManagedReference)));
    }

    private static int[] Pop(WasmEvaluator run, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => run.PopI32()).Reverse()];

    private static WasmEvaluator Run(IRuntimeIntrinsicEmitter emitter, RuntimeIntrinsicEmissionRequest request,
        Action<uint, WasmEvaluator> call, params int[] arguments)
    {
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        emitter.Emit(request, writer);
        var run = new WasmEvaluator(writer.ToInstructions()) { Call = call };
        for (var index = 0; index < arguments.Length; index++)
            run.SetI32(request.Local(index, CliValueKind.I4), arguments[index]);
        run.Run();
        Assert.Empty(run.Stack);
        return run;
    }
}
