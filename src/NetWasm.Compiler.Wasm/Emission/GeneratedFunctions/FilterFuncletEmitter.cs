// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class FilterFuncletEmitter(
ITargetLayout layouts,
    IValueFrameLayoutPlanner valueFrames,
    IExceptionPayloadBlockEmitter exceptions,
    IGeneratedFunctionWriterFactory writers,
    IStructResultScratchPlanner structResultScratch,
    IFilterBodyReader filterBodies) : IFilterFuncletEmitter
{
    // A method's filters share its value frame plan: it is planned once per method and plans, not once per filter, so
    // a method with a filter at every level of its nesting does not plan its whole frame again for each of them.
    private static readonly ConditionalWeakTable<StructuredMethod, PlannedFrame> s_frames = new();

    private sealed record PlannedFrame(NativeImportPlan? NativeImports, MemberExecutionPlan? MemberExecution,
        ValueFrameLayout Layout);

    public FilterFuncletEmission Emit(
        FilterFunclet filter,
        FilterEnvironmentLayout environment,
        MethodRootMap rootMap,
        IFilterSequenceEmitter emitSequence,
        MemberExecutionPlan? memberExecution = null,
        OptionalFunctionIndex managedThrowFunction = default,
        NativeImportPlan? nativeImports = null)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(rootMap);
        ArgumentNullException.ThrowIfNull(emitSequence);

        var header = filter.Method.Header;
        const int parameterCount = 2;
        var localBase = parameterCount;
        var stackBase = checked(localBase + header.Locals.Length);
        var stackLocals = WasmLocalLayoutPlanner.CreateEvaluationStack(
            stackBase,
            header.MaxStack);
        var objectTemporary = stackLocals.End;
        var rootFrame = checked(objectTemporary + 1);
        var exceptionTemporary = checked(rootFrame + 1);
        var filterRootFrame = checked(exceptionTemporary + 1);
        var interopDescriptor = checked(filterRootFrame + 1);
        var interopResult = checked(interopDescriptor + 1);
        var interopHandle = checked(interopResult + 1);
        var numericTemporaryI4 = checked(interopHandle + 1);
        var numericTemporaryI8 = checked(numericTemporaryI4 + 1);
        var dispatcherProgramCounter = checked(numericTemporaryI8 + 1);
        // The filter's frame is its method's, which reserves storage for the method's native calls by their plan.
        var valueLayout = Frame(filter.Method, nativeImports, memberExecution) with
        {
            Size = environment.Size,
        };
        // One builder for the locals added below, as MethodEmissionContextFactory does: ImmutableArray.Add copies.
        var localTypes = WasmLocalLayoutPlanner.CreateFilterLocals(header).ToBuilder();
        var anchorLocals = ImmutableDictionary.CreateBuilder<int, int>();
        for (var index = 0; index < rootMap.AnchorPlan.Anchors.Length; index++)
        {
            if (environment.AnchorOffsets.ContainsKey(index)) continue;
            anchorLocals.Add(index, checked(parameterCount + localTypes.Count));
            localTypes.Add(CliValueKind.ManagedAddress);
        }
        // The locals the filter's calls move returned fields through, last, as a method's are.
        var structResults = new Dictionary<CliValueKind, ImmutableArray<int>.Builder>();
        foreach (var kind in structResultScratch.Plan(
                     filterBodies.Read(filter.Method, filter.Clause.FilterBody), memberExecution))
        {
            if (!structResults.TryGetValue(kind, out var ofKind)) structResults.Add(kind, ofKind = ImmutableArray.CreateBuilder<int>());
            ofKind.Add(checked(parameterCount + localTypes.Count));
            localTypes.Add(kind);
        }
        var context = new MethodEmissionContext(
            rootMap,
            localBase,
            stackBase,
            stackLocals,
            objectTemporary,
            rootFrame,
            exceptionTemporary,
            ImmutableDictionary<StructuredExceptionGroupId, int>.Empty,
            ImmutableDictionary<StructuredExceptionGroupId, int>.Empty,
            1,
            valueLayout,
            filterRootFrame,
            environment,
            0,
            interopDescriptor,
            interopResult,
            interopHandle,
            numericTemporaryI4,
            numericTemporaryI8,
            dispatcherProgramCounter,
            IsFilterFunclet: true,
            CallerIdentity: filter.CallerIdentity)
        {
            AnchorLocals = anchorLocals.ToImmutable(),
            ManagedThrowFunction = managedThrowFunction,
            StructResultLocals = structResults.Count == 0
                ? StructResultLocals.Empty
                : new(structResults.ToImmutableDictionary(static pair => pair.Key, static pair => pair.Value.ToImmutable())),
        };
        var output = writers.Create();
        var code = output.Instructions;
        WasmLocalDeclarationWriter.Write(
            output.Bytes,
            localTypes.ToImmutable(),
            layouts.Target);
        WriteLocalGet(code, 1);
        if (environment.RootFrameOffset != 0)
        {
            EmitAddressConstant(code, environment.RootFrameOffset);
            EmitAddressAdd(code);
        }
        EmitReferenceLoad(code);
        WriteLocalSet(code, filterRootFrame);
        WriteLocalGet(code, 1);
        if (environment.ParentRootFrameOffset != 0)
        {
            EmitAddressConstant(code, environment.ParentRootFrameOffset);
            EmitAddressAdd(code);
        }
        EmitReferenceLoad(code);
        WriteLocalSet(code, rootFrame);
        exceptions.Emit(code);
        WriteTryTableCatch(code, 0, 0);
        WriteLocalGet(code, 0);
        WriteLocalSet(code, WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            stackLocals,
            0,
            CliValueKind.ManagedReference,
            layouts.Target));
        var sequenceEmission = emitSequence.Emit(
            code,
            filter.Method,
            filter.Clause.FilterBody ?? throw new InvalidOperationException(
                "A filter clause has no filter body."),
            context);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
        WriteI32Constant(code, 0);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Return));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return new(
            output.Snapshots.Read(),
            sequenceEmission.OriginalBlockEmissionCounts);
    }

    private ValueFrameLayout Frame(StructuredMethod method, NativeImportPlan? nativeImports,
        MemberExecutionPlan? memberExecution)
    {
        if (s_frames.TryGetValue(method, out var planned) &&
            ReferenceEquals(planned.NativeImports, nativeImports) &&
            ReferenceEquals(planned.MemberExecution, memberExecution))
        {
            return planned.Layout;
        }
        var layout = valueFrames.Create(method, nativeImports, memberExecution);
        s_frames.AddOrUpdate(method, new(nativeImports, memberExecution, layout));
        return layout;
    }

    private void EmitAddressConstant(IWasmInstructionWriter code, int value)
    {
        if (layouts.Target.UsesMemory64)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I64Constant,
                WasmInstructionOperand.Signed64(value)));
        }
        else
        {
            WriteI32Constant(code, value);
        }
    }

    private void EmitAddressAdd(IWasmInstructionWriter code)
    {
        if (layouts.Target.UsesMemory64)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64Add));
        }
        else
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Add));
        }
    }

    private void EmitReferenceLoad(IWasmInstructionWriter code)
    {
        var (opcode, alignment) = layouts.Target.UsesMemory64
            ? (WasmOpcodes.I64Load, 3u)
            : (WasmOpcodes.I32Load, 2u);
        code.Write(WasmInstruction.WithOperand(
            opcode,
            WasmInstructionOperand.Memory(alignment, 0)));
    }

    private static void WriteLocalGet(IWasmInstructionWriter code, int index) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(checked((uint)index))));

    private static void WriteLocalSet(IWasmInstructionWriter code, int index) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned(checked((uint)index))));

    private static void WriteI32Constant(IWasmInstructionWriter code, int value) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(value)));

    private static void WriteTryTableCatch(
        IWasmInstructionWriter code,
        int tagIndex,
        int labelDepth) =>
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable,
            WasmInstructionOperand.TryTableCatch(
                WasmOpcodes.EmptyBlockType,
                checked((uint)tagIndex),
                checked((uint)labelDepth))));
}
