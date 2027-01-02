// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Encoding;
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
        var roots = new MarkingRootPublication();
        var run = Run(new StringAllocateIntrinsicEmitter(Layout, Imports, new AddressInstructionEmitter(Layout), new ThrowingCall(), roots),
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

        Assert.Empty(roots.Published);
        Assert.Equal([0, 21, Layout.StringTypeId.Value], arguments);
        Assert.Equal(allocated == 0, run.Stopped);
        Assert.Equal(allocated == 0 ? (int)ManagedExceptionKind.OutOfMemory : null, thrown);
        Assert.Equal(allocated, run.I32(request.Local(0, CliValueKind.ManagedReference)));
    }

    // A string whose call left its roots to the allocation takes its slot from a run, where nothing is published. Only
    // where the run has none are the roots published, before the call that may collect.
    [Theory]
    [InlineData(3000, 0, 1)]
    [InlineData(0, 3000, 2)]
    [InlineData(0, 0, 3)]
    public void AStringsRootsArePublishedOnlyBeforeItsFallback(int fromRun, int fromFallback, int calls)
    {
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.StringAllocate, [CliValueKind.I4]);
        request = request with { Call = request.Call with { LeavesRootsToTargets = true } };
        var selection = request.Instruction.Target.RuntimeImportSelection;
        var made = new List<uint>();
        var roots = new CountingPublication();
        var run = Run(new StringAllocateIntrinsicEmitter(Layout, Imports, new AddressInstructionEmitter(Layout), new ThrowingCall(), roots),
            request, (function, run) =>
            {
                made.Add(function);
                if (function == ThrowingCall.Function)
                {
                    Assert.Equal((int)ManagedExceptionKind.OutOfMemory, run.PopI32());
                    return;
                }
                if (function == CountingPublication.Function) return;
                Assert.Equal([21, Layout.StringTypeId.Value], Pop(run, 2));
                run.PushI32(function == Imports.Resolve(RuntimeImportSymbol.AllocateStringFromRun, selection) ? fromRun : fromFallback);
            }, 21);

        uint[] expected =
        [
            (uint)Imports.Resolve(RuntimeImportSymbol.AllocateStringFromRun, selection), CountingPublication.Function,
            (uint)Imports.Resolve(RuntimeImportSymbol.AllocateStringFallback, selection), ThrowingCall.Function,
        ];
        Assert.Equal(expected.Take(calls == 1 ? 1 : calls + 1), made);
        Assert.Same(request.Instruction, roots.Instruction);
        Assert.Equal(calls == 3, run.Stopped);
        if (!run.Stopped) Assert.Equal(fromRun + fromFallback, run.I32(request.Local(0, CliValueKind.ManagedReference)));
        Assert.Throws<ArgumentNullException>(() =>
            new StringAllocateIntrinsicEmitter(Layout, Imports, new AddressInstructionEmitter(Layout), new ThrowingCall(), null!));
    }

    // Publishes by a call, so that a run shows whether it came there.
    private sealed class CountingPublication : IRootPublicationEmitter
    {
        public const uint Function = 7777;

        public InstructionEmissionRequest? Instruction { get; private set; }

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, bool constructorCall = false)
        {
            Instruction = request;
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(Function)));
        }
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
