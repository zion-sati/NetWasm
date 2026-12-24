// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// The body of the module's runtime state initializer, which every entry reaches. Its
// registrations scale with the program's types, so no entry carries its own copy. It runs no
// managed code, so a component's instantiation, which may not wait, may call it.
internal sealed class RuntimeInitializerFunctionEmitter(
    ITargetLayout layouts,
    IStaticDataLayout staticData,
    IRuntimeImportResolver runtimeImports,
    IAddressInstructionEmitter addresses,
    IRuntimeCoreInitializer runtimeCore,
    IGeneratedFunctionWriterFactory writers) : IRuntimeInitializerFunctionEmitter
{
    public byte[] Emit(RuntimeInitializationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var code = writers.Create();
        WasmLocalDeclarationWriter.Write(code.Bytes, [], layouts.Target);
        Initialize(code, plan);
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();
    }

    private void Initialize(
        GeneratedFunctionWriterLease code,
        RuntimeInitializationPlan plan)
    {
        // Several entries reach this function: a component's instantiation and then its entry point, or each call of an
        // export. All of the state lasts for the instance, so only the first of them readies it.
        runtimeCore.Initialize(code, plan.StaticDataEnd, plan.PatchReserve);
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        InitializeState(code, plan);
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void InitializeState(GeneratedFunctionWriterLease code, RuntimeInitializationPlan plan)
    {
        if (plan.RuntimeImportSelection.IncludeFinalization)
        {
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                    RuntimeImportSymbol.InitializeFinalization,
                    plan.RuntimeImportSelection))));
        }
        if (!plan.StackTraceMethods.Symbols.IsEmpty)
        {
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(
                    plan.StackTraceMethods.ExceptionTraceOffset)));
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(
                    plan.StackTraceMethods.StringTypeId)));
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                    RuntimeImportSymbol.StackTraceInitialize,
                    plan.RuntimeImportSelection))));
        }
        // CoreLib's sidecar readers find the descriptor through a static word.
        if (plan.SidecarSlotAddress is int slot && plan.SidecarDescriptorAddress is int descriptor)
        {
            addresses.Emit(code.Instructions, slot);
            addresses.Emit(code.Instructions, descriptor);
            code.Instructions.Write(layouts.Target.AddressSize == sizeof(long)
                ? WasmInstruction.WithOperand(WasmOpcodes.I64Store, WasmInstructionOperand.Memory(3, 0))
                : WasmInstruction.WithOperand(WasmOpcodes.I32Store, WasmInstructionOperand.Memory(2, 0)));
        }
        RegisterState(code, plan);
        if (plan.NativeCallbackReadinessAddress is int readinessAddress)
        {
            addresses.Emit(code.Instructions, readinessAddress);
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(1)));
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Store,
                WasmInstructionOperand.Memory(2, 0)));
        }
    }

    private void RegisterState(GeneratedFunctionWriterLease code, RuntimeInitializationPlan plan)
    {
        // One table registers every type; the runtime keeps what its hot paths read.
        addresses.Emit(code.Instructions, staticData.TypeTableAddress);
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.RegisterTypes))));
        if (staticData.StaticRootTableAddress != 0)
        {
            addresses.Emit(code.Instructions, staticData.StaticRootTableAddress);
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                    RuntimeImportSymbol.RegisterStaticRoots))));
        }
        // The static Type objects become the objects of the types they name,
        // which are registered above.
        if (staticData.TypeObjectCount != 0)
        {
            addresses.Emit(code.Instructions, staticData.TypeObjectTableAddress);
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(staticData.TypeObjectCount)));
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(staticData.TypeObjectSize)));
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                    RuntimeImportSymbol.RegisterTypeObjects,
                    plan.RuntimeImportSelection))));
        }
        // The shared arrays' cast table, for a program that allocates them.
        if (staticData.SharedArrayTargetsAddress != 0)
        {
            addresses.Emit(code.Instructions, staticData.SharedArrayTargetsAddress);
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(staticData.SharedArrayTargetCount)));
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                    RuntimeImportSymbol.RegisterSharedArrays,
                    plan.RuntimeImportSelection))));
        }
        // GetType on a receiver of unknown type reads the runtime's cache of
        // Type objects through this word.
        if (staticData.TypeObjectCacheAddress != 0)
        {
            addresses.Emit(code.Instructions, staticData.TypeObjectCacheAddress);
            code.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                    RuntimeImportSymbol.TypeObjectCache,
                    plan.RuntimeImportSelection))));
            ManagedMemoryEmitter.EmitStoreBySize(
                code.Instructions,
                layouts.Target,
                0,
                layouts.Target.ObjectReferenceSize);
        }
    }
}
