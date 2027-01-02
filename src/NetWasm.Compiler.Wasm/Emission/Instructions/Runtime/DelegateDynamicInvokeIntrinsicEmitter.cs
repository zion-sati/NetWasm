// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class DelegateDynamicInvokeIntrinsicEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    IMemberDescriptorLayout descriptors,
    ITypeLayoutProvider types,
    IValueLayoutProvider values,
    IRuntimeObjectLayout objects,
    IDynamicArgumentCheckEmitter argumentChecks,
    IDynamicArgumentLoadEmitter argumentLoads,
    IRuntimeImportResolver runtimeImports,
    IImplicitExceptionEmitter exceptions,
    IRootPublicationEmitter roots,
    IKeyedDispatchEmitter keyedDispatch,
    IExceptionPayloadBlockEmitter exceptionPayloadBlocks,
    INullableTypeResolver nullableTypes,
    INullableBoxEmitter nullableBoxes,
    IValueFrameAddressEmitter valueFrames,
    IReferenceWriteBarrierEmitter writeBarrier,
    IValueTemporaryStoreEmitter storedTemporaries,
    IValueTemporaryLoadEmitter loadedTemporaries,
    IValueTypeArgumentConventionFactory argumentConventions,
    IValueTypeResultConventionFactory resultConventions) : IRuntimeIntrinsicEmitter
{
    private static readonly CliTypeIdentity ObjectReference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ValidateSignature(request);
        var plan = request.Instruction.Target.MethodPlans.MemberExecution.Plan.Read().DelegateInvocation ??
            throw RuntimeContract("DynamicInvoke has no compiler plan");
        ValidatePlan(plan);
        if (plan.Methods.Values.Any(method =>
                nullableTypes.Resolve(method.Signature.ReturnSignatureType) is not null &&
                request.Instruction.Context.ValueLayout.FindMemberResult(
                    request.Instruction.Instruction.Offset, method.Signature.ReturnSignatureType) is null))
        {
            throw RuntimeContract("DynamicInvoke nullable results require planned return storage");
        }

        roots.Emit(request.Instruction, code);
        int descriptorLocal = request.Local(0, CliValueKind.ManagedReference);
        int receiverLocal = request.Local(1, CliValueKind.ManagedReference);
        int argumentsLocal = request.Local(2, CliValueKind.ManagedReference);
        // The descriptor names the method: its address picks the case, searched among the methods' descriptors.
        var methods = plan.Methods.Values
            .OrderBy(method => method.CanonicalName, StringComparer.Ordinal)
            .Select(method => (Key: descriptors.GetDescriptorAddress(method), Emit: (Action)(() => EmitCase(method))));
        keyedDispatch.Emit(code, new NumberedDispatch(
            descriptorLocal,
            layouts.Target.UsesMemory64,
            methods,
            () => EmitThrow(request, code, plan.UnsupportedTarget)));

        void EmitCase(MethodInstanceModel method)
        {
            EmitArgumentArityCheck(
                request,
                code,
                argumentsLocal,
                method.Signature.ParameterSignatureTypes.Length,
                plan.ParameterCountTarget);
            PrepareArguments(request, code, argumentsLocal, method, plan.ArgumentTarget);
            PrepareResult(request, code, method.Signature.ReturnSignatureType);
            roots.Emit(request.Instruction, code);
            EmitWrappedInvocation(
                request,
                code,
                receiverLocal,
                argumentsLocal,
                method,
                plan.InvocationTarget);
            MarkValueArguments(code, argumentsLocal, method);
            EmitPostInvocationResult(request, code, method.Signature.ReturnSignatureType);
        }
    }

    private void PrepareArguments(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int argumentsLocal,
        MethodInstanceModel method,
        MethodInstanceModel argumentTarget)
    {
        for (var index = 0; index < method.Signature.ParameterSignatureTypes.Length; index++)
        {
            var signatureType = method.Signature.ParameterSignatureTypes[index];
            var parameter = signatureType.StackKind == CliValueKind.ManagedAddress
                ? signatureType.ElementType!
                : signatureType;
            EmitArgumentReference(code, argumentsLocal, index);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned(
                    (uint)request.Instruction.Context.ObjectTemporary)));
            if (parameter.StackKind == CliValueKind.ManagedReference)
            {
                EmitReferenceValidation(
                    request,
                    code,
                    parameter,
                    argumentTarget);
                continue;
            }

            EmitBox(request, code, argumentsLocal, index, signatureType, argumentTarget);
            if (signatureType.StackKind != CliValueKind.ManagedAddress) argumentChecks.Emit(request, code, parameter);
        }
    }

    private void PrepareResult(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity resultType)
    {
        if (resultType.StackKind is CliValueKind.Void or CliValueKind.ManagedReference ||
            nullableTypes.Resolve(resultType) is not null)
        {
            return;
        }
        AllocateBox(
            code,
            resultType,
            request.Local(0, CliValueKind.ManagedReference), request.Instruction.Context.ManagedThrowFunction);
    }

    private void EmitWrappedInvocation(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int receiverLocal,
        int argumentsLocal,
        MethodInstanceModel method,
        MethodInstanceModel invocationTarget)
    {
        // The exception frame lets the catch rewind the frames the failed target
        // left before TargetInvocationException captures its stack trace.
        var catchFrame = request.Instruction.Context.InlineCatchFrame;
        ManagedMemoryEmitter.EmitAddressConstant(code, layouts.Target, 0);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(0)));
        CallRuntime(code, RuntimeImportSymbol.ExceptionFrameEnter);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)catchFrame)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptionPayloadBlocks.Emit(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable,
            WasmInstructionOperand.TryTableCatch(
                WasmOpcodes.EmptyBlockType,
                0,
                0)));
        EmitTypedInvocation(request, code, receiverLocal, argumentsLocal, method);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)catchFrame)));
        CallRuntime(code, RuntimeImportSymbol.ExceptionFrameLeave);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Branch,
            WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)catchFrame)));
        CallRuntime(code, RuntimeImportSymbol.ExceptionFrameUnwind);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned(
                (uint)request.FunctionIndices.Resolve(invocationTarget))));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Local(0, CliValueKind.ManagedReference))));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitTypedInvocation(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int receiverLocal,
        int argumentsLocal,
        MethodInstanceModel method)
    {
        var resultType = method.Signature.ReturnSignatureType;
        void EmitCall(IWasmInstructionWriter code)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)receiverLocal)));
            for (var index = 0; index < method.Signature.ParameterSignatureTypes.Length; index++)
            {
                EmitCallArgument(
                    request,
                    code,
                    argumentsLocal,
                    index,
                    method.Signature.ParameterSignatureTypes[index]);
            }
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned(
                    (uint)request.Instruction.Target.FunctionIndices
                        .GetDelegateInvokeHelper(method.DeclaringType.CanonicalName).Value)));
        }
        // A struct result goes to the box allocated before the call, a nullable one to the frame's storage for it, as
        // the invoke's return convention takes it.
        if (resultType.StackKind == CliValueKind.ValueType)
        {
            resultConventions.Create(resultType).Emit(code, writer =>
            {
                if (nullableTypes.Resolve(resultType) is not null) EmitMemberResultAddress(request, writer, resultType);
                else EmitBoxPayloadAddress(writer, request.Local(0, CliValueKind.ManagedReference), resultType);
            }, new(request.Instruction.Context.StructResultLocals, request.Instruction.Context.VectorScratch), EmitCall);
        }
        else
        {
            EmitCall(code);
        }
        PreserveInvocationResult(request, code, resultType);
    }

    private void EmitCallArgument(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int argumentsLocal,
        int index,
        CliTypeIdentity signatureType)
    {
        if (signatureType.StackKind == CliValueKind.ManagedAddress)
        {
            var element = signatureType.ElementType!;
            if (element.StackKind == CliValueKind.ManagedReference)
            {
                EmitArgumentSlotAddress(code, argumentsLocal, index);
            }
            else
            {
                EmitArgumentReference(code, argumentsLocal, index);
                EmitBoxPayloadAddress(code, element);
            }
            return;
        }

        if (signatureType.StackKind == CliValueKind.ValueType)
        {
            // A struct goes from its box, by its address or its fields as the invoke's parameter takes it.
            argumentConventions.Create(signatureType).Emit(code, writer =>
            {
                EmitArgumentReference(writer, argumentsLocal, index);
                EmitBoxPayloadAddress(writer, signatureType);
            }, new(Scratch: request.Instruction.Context.VectorScratch));
            return;
        }
        EmitArgumentReference(code, argumentsLocal, index);
        if (signatureType.StackKind == CliValueKind.ManagedReference)
        {
            return;
        }
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)request.Instruction.Context.ObjectTemporary)));
        argumentLoads.Emit(request, code, signatureType);
    }

    private void PreserveInvocationResult(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity resultType)
    {
        int resultLocal = request.Local(0, CliValueKind.ManagedReference);
        if (resultType.StackKind == CliValueKind.Void)
        {
            return;
        }
        if (resultType.StackKind == CliValueKind.ManagedReference)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)resultLocal)));
            return;
        }
        if (resultType.StackKind == CliValueKind.ValueType)
        {
            return;
        }

        storedTemporaries.Emit(code, request.Instruction.Context, resultType.StackKind);
        EmitBoxPayloadAddress(code, resultLocal, resultType);
        loadedTemporaries.Emit(code, request.Instruction.Context, resultType.StackKind);
        var layout = values.GetValueLayout(resultType);
        ManagedMemoryEmitter.EmitStoreByType(
            code,
            layouts.Target,
            0,
            resultType,
            layout.Size, scratch: request.Instruction.Context.VectorScratch);
    }

    private void EmitPostInvocationResult(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity resultType)
    {
        int resultLocal = request.Local(0, CliValueKind.ManagedReference);
        if (resultType.StackKind == CliValueKind.Void)
        {
            addresses.Emit(code, 0);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)resultLocal)));
            return;
        }
        var underlying = nullableTypes.Resolve(resultType);
        if (underlying is null)
        {
            // A struct result: the callee wrote it into the box allocated before the call, which a collection
            // during the call may have made old.
            if (resultType.StackKind == CliValueKind.ValueType)
                writeBarrier.Emit(request.Instruction, code, resultLocal, resultType);
            return;
        }
        EmitMemberResultAddress(request, code, resultType);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Instruction.Context.ObjectTemporary)));
        nullableBoxes.Emit(
            code,
            underlying,
            request.Instruction.Context.ObjectTemporary,
            resultLocal, request.Instruction.Context.ManagedThrowFunction,
            request.Instruction.Target.ObjectAllocation,
            request.Instruction.Context.VectorScratch);
    }

    private void EmitReferenceValidation(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity targetType,
        MethodInstanceModel argumentTarget)
    {
        int objectLocal = request.Instruction.Context.ObjectTemporary;
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)objectLocal)));
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)objectLocal)));
        code.Write(WasmInstruction.Constant(types.GetObjectLayout(targetType).TypeId, wide: false));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned(
                (uint)runtimeImports.Resolve(request.Instruction.Target.RuntimeImportSelection.IsAssignable,
                    request.Instruction.Target.RuntimeImportSelection))));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitThrow(request, code, argumentTarget);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitExactValueValidation(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity targetType,
        MethodInstanceModel argumentTarget)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Instruction.Context.ObjectTemporary)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.Constant(types.GetObjectLayout(targetType).TypeId, wide: false));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitThrow(request, code, argumentTarget);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    // The array is a copy that DelegateMetadata.DynamicInvokeOnCopy made. Its boxes are the caller's.
    private void EmitBox(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int argumentsLocal,
        int index,
        CliTypeIdentity signatureType,
        MethodInstanceModel argumentTarget)
    {
        var isReference = signatureType.StackKind == CliValueKind.ManagedAddress;
        int objectLocal = request.Instruction.Context.ObjectTemporary;
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)objectLocal)));
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        AllocateBox(code, isReference ? signatureType.ElementType! : signatureType, objectLocal, request.Instruction.Context.ManagedThrowFunction);
        if (isReference)
        {
            // The target writes into the box.
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
            EmitExactValueValidation(request, code, signatureType.ElementType!, argumentTarget);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)objectLocal)));
            CallRuntime(code, RuntimeImportSymbol.BoxedValueClone);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)objectLocal)));
            EmitAllocationCheck(code, objectLocal, request.Instruction.Context.ManagedThrowFunction);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        EmitArgumentSlotAddress(code, argumentsLocal, index);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)objectLocal)));
        ManagedMemoryEmitter.EmitStoreBySize(
            code,
            layouts.Target,
            0,
            layouts.Target.ObjectReferenceSize);
        // The caller's array may be older than the box just allocated for it. The box is in the scratch
        // local, so the slot's address is worked out again.
        writeBarrier.Emit(request.Instruction, code,
            writer => EmitArgumentSlotAddress(writer, argumentsLocal, index), ObjectReference);
        if (!isReference) code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    // The caller's array keeps what went by value (DelegateMetadata.DynamicInvokeOnCopy). An array is never older than itself: there is
    // no write to record.
    private void MarkValueArguments(IWasmInstructionWriter code, int argumentsLocal, MethodInstanceModel method)
    {
        for (var index = 0; index < method.Signature.ParameterSignatureTypes.Length; index++)
        {
            if (method.Signature.ParameterSignatureTypes[index].StackKind is CliValueKind.ManagedAddress or CliValueKind.ManagedReference) continue;
            EmitArgumentSlotAddress(code, argumentsLocal, index);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)argumentsLocal)));
            ManagedMemoryEmitter.EmitStoreBySize(code, layouts.Target, 0, layouts.Target.ObjectReferenceSize);
        }
    }

    private void AllocateBox(
        IWasmInstructionWriter code,
        CliTypeIdentity type,
        int destinationLocal,
        OptionalFunctionIndex throwFunction)
    {
        var layout = types.GetObjectLayout(type);
        addresses.Emit(code, layout.Size);
        code.Write(WasmInstruction.Constant(layout.TypeId, wide: false));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned(
                (uint)runtimeImports.Resolve(RuntimeImportSymbol.Allocate))));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)destinationLocal)));
        EmitAllocationCheck(code, destinationLocal, throwFunction);
    }

    private void EmitAllocationCheck(IWasmInstructionWriter code, int allocatedLocal, OptionalFunctionIndex throwFunction)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)allocatedLocal)));
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code, ManagedExceptionKind.OutOfMemory, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitArgumentArityCheck(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int argumentsLocal,
        int expectedCount,
        MethodInstanceModel target)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)argumentsLocal)));
        addresses.Emit(code, AddressOperation.EqualZero);
        if (expectedCount == 0)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.If,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            EmitArgumentCountMismatch(request, code, argumentsLocal, expectedCount, target);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            return;
        }

        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitThrow(request, code, target);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        EmitArgumentCountMismatch(request, code, argumentsLocal, expectedCount, target);
    }

    private void EmitArgumentCountMismatch(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int argumentsLocal,
        int expectedCount,
        MethodInstanceModel target)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)argumentsLocal)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, (uint)objects.ArrayLengthOffset)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(expectedCount)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitThrow(request, code, target);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitArgumentReference(
        IWasmInstructionWriter code,
        int argumentsLocal,
        int index)
    {
        EmitArgumentSlotAddress(code, argumentsLocal, index);
        ManagedMemoryEmitter.EmitReferenceLoad(code, layouts.Target, 0);
    }

    private void EmitArgumentSlotAddress(
        IWasmInstructionWriter code,
        int argumentsLocal,
        int index)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)argumentsLocal)));
        ManagedMemoryEmitter.EmitReferenceLoad(
            code,
            layouts.Target,
            objects.ArrayDataPointerOffset);
        if (index == 0)
        {
            return;
        }
        addresses.Emit(code, checked(index * layouts.Target.ObjectReferenceSize));
        addresses.Emit(code, AddressOperation.Add);
    }

    private void EmitBoxPayloadAddress(
        IWasmInstructionWriter code,
        CliTypeIdentity type)
    {
        var layout = values.GetValueLayout(type);
        addresses.Emit(
            code,
            WasmTargetLayout.Align(layouts.Target.ObjectHeaderSize, layout.Alignment));
        addresses.Emit(code, AddressOperation.Add);
    }

    private void EmitBoxPayloadAddress(
        IWasmInstructionWriter code,
        int objectLocal,
        CliTypeIdentity type)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)objectLocal)));
        EmitBoxPayloadAddress(code, type);
    }

    private void EmitMemberResultAddress(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity type) =>
        valueFrames.Emit(
            code,
            request.Instruction.Context,
            request.Instruction.Context.ValueLayout.FindMemberResult(
                request.Instruction.Instruction.Offset, type)!.Value);

    private static void EmitThrow(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        MethodInstanceModel target)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned(
                (uint)request.FunctionIndices.Resolve(target))));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Local(0, CliValueKind.ManagedReference))));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
    }

    private static void ValidateSignature(RuntimeIntrinsicEmissionRequest request)
    {
        if (!request.Method.Signature.ParameterTypes.AsSpan().SequenceEqual(
                [
                    CliValueKind.ManagedReference,
                    CliValueKind.ManagedReference,
                    CliValueKind.ManagedReference,
                ]) ||
            request.Method.Signature.ReturnType != CliValueKind.ManagedReference)
        {
            throw RuntimeContract("DynamicInvoke contradicts its runtime signature");
        }
    }

    private void ValidatePlan(DelegateDynamicInvokePlan plan)
    {
        foreach (var pair in plan.Methods)
        {
            var method = pair.Value;
            if (!StringComparer.Ordinal.Equals(pair.Key, method.CanonicalName) ||
                method.Definition.Name != "Invoke" ||
                method.Definition.IsStatic ||
                method.DeclaringType.ContainsGenericParameters)
            {
                throw RuntimeContract("DynamicInvoke contains contradictory delegate facts");
            }
            ValidateResult(method.Signature.ReturnSignatureType);
            foreach (var parameter in method.Signature.ParameterSignatureTypes)
            {
                ValidateParameter(parameter);
            }
        }
        ValidateSupport(plan.UnsupportedTarget, 0);
        ValidateSupport(plan.ArgumentTarget, 0);
        ValidateSupport(plan.ParameterCountTarget, 0);
        ValidateSupport(plan.InvocationTarget, 1);
    }

    private void ValidateResult(CliTypeIdentity type)
    {
        if (type.StackKind == CliValueKind.Void)
        {
            return;
        }
        ValidateValue(type, allowNullable: true);
    }

    private void ValidateParameter(CliTypeIdentity type)
    {
        if (type.StackKind != CliValueKind.ManagedAddress)
        {
            ValidateValue(type, allowNullable: false);
            return;
        }
        ValidateValue(
            type.ElementType ?? throw RuntimeContract(
                "DynamicInvoke by-reference parameter has no element type"),
            allowNullable: false);
    }

    private void ValidateValue(CliTypeIdentity type, bool allowNullable)
    {
        if (type.ContainsGenericParameters ||
            type.StackKind is not (
                CliValueKind.ManagedReference or
                CliValueKind.I4 or CliValueKind.I8 or
                CliValueKind.F4 or CliValueKind.F8 or
                CliValueKind.NativeInt or CliValueKind.V128 or CliValueKind.ValueType) ||
            !allowNullable && nullableTypes.Resolve(type) is not null)
        {
            throw RuntimeContract(
                $"DynamicInvoke cannot preserve '{type.CanonicalName}'");
        }
    }

    private static void ValidateSupport(MethodInstanceModel method, int parameters)
    {
        if (!method.Definition.IsStatic ||
            method.Signature.ParameterSignatureTypes.Length != parameters ||
            method.Signature.ReturnType != CliValueKind.ManagedReference)
        {
            throw RuntimeContract("DynamicInvoke support target has an invalid signature");
        }
    }

    private void CallRuntime(IWasmInstructionWriter code, RuntimeImportSymbol symbol) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(symbol))));

    private static CompilerException RuntimeContract(string message) => new(
        new CompilerDiagnostic(DiagnosticCode.RuntimeContract, message));
}
