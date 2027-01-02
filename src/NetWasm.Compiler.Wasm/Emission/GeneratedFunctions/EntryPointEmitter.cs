// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class EntryPointEmitter(
    ITargetLayout layouts,
    IFinalizerSafepointEmitter safepoints,
    IEntryRuntimeInitializer runtimeInitialization,
    IStaticInitializationEmitter staticInitialization,
    IUnhandledExceptionBoundaryEmitter unhandledExceptions,
    IGeneratedFunctionWriterFactory writers) : IEntryPointEmitter
{
    private readonly IStaticInitializationEmitter _staticInitialization =
        staticInitialization ?? throw new ArgumentNullException(nameof(staticInitialization));

    public byte[] Emit(
        MethodDefinitionModel entryPoint,
        RuntimeInitializationPlan initialization,
        bool hasFinalizers,
        IFunctionIndexResolver functionIndices,
        bool reportTerminalExceptions = true,
        EntityKey? argumentFactory = null,
        MethodInstanceModel? completion = null,
        ImmutableArray<EntityKey> startupPreflights = default,
        EntityKey? processExit = null,
        bool initializesRuntime = true)
    {
        // A completion receives the entry point's result and returns the process result in its
        // place, as AsyncEntryPoint.Run does for an asynchronous Main's task.
        var resultKind = completion?.Signature.ReturnType ?? entryPoint.Signature.ReturnType;
        var hasResult = resultKind != CliValueKind.Void;
        var wrapperParameterCount = argumentFactory is null
            ? entryPoint.WasmParameterTypes.Length
            : 0;
        var resultLocal = wrapperParameterCount;
        var code = writers.Create();
        WasmLocalDeclarationWriter.Write(
            code.Bytes,
            [.. (hasResult ? [resultKind] : Array.Empty<CliValueKind>()), .. UnhandledExceptionBoundary.LocalKinds],
            layouts.Target);
        void EmitBody()
        {
            // A callback-lifted entry's callback runs after its start initialized the runtime.
            if (initializesRuntime)
            {
                runtimeInitialization.Initialize(code, initialization);
            }
            // The startup preflights may wait on wasi:filesystem, which only an
            // async-typed call such as wasi:cli/run may do; initialization may not.
            foreach (var preflight in startupPreflights.IsDefault ? [] : startupPreflights)
            {
                code.Instructions.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Call,
                    WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(preflight))));
            }
            _staticInitialization.Emit(new(entryPoint.DeclaringType, null, Lookups.Of(initialization.StaticInitializerGuards), IsMethodInvocation: true),
                code.Instructions, functionIndices);
            if (argumentFactory is { } factory)
            {
                code.Instructions.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Call,
                    WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(
                        factory))));
            }
            else
            {
                for (var index = 0; index < entryPoint.WasmParameterTypes.Length; index++)
                {
                    code.Instructions.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.LocalGet,
                        WasmInstructionOperand.Unsigned((uint)index)));
                }
            }
            code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(
                    entryPoint.Key))));
            if (completion is not null)
            {
                code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
                    WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(completion))));
            }
            if (hasResult)
            {
                code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet,
                    WasmInstructionOperand.Unsigned((uint)resultLocal)));
            }
            // The process is exiting: CoreLib ends the standard streams it opened and, given an
            // int Main's result, exits with it when it is not zero.
            if (processExit is { } exit)
            {
                if (hasResult)
                {
                    code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
                        WasmInstructionOperand.Unsigned((uint)resultLocal)));
                }
                code.Instructions.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Call,
                    WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(exit))));
            }
            if (hasFinalizers)
            {
                safepoints.Emit(code.Instructions, initialization);
            }
        }

        if (reportTerminalExceptions)
        {
            unhandledExceptions.Emit(
                code.Instructions,
                new(initialization.RuntimeImportSelection, resultLocal + (hasResult ? 1 : 0), resultKind, resultLocal),
                EmitBody);
        }
        else
        {
            EmitBody();
            if (hasResult)
                code.Instructions.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
                    WasmInstructionOperand.Unsigned((uint)resultLocal)));
        }
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.Return));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();
    }
}
