// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

/// <summary>
/// In a program an edit takes the place of, a delegate may have been made of a lambda or a local function the edit took away. Its
/// function stays in the function table a hot-reload build's module gets (FunctionSlotWriter), at the index the delegate holds, so
/// the call goes there. A target that is not null is the function's first argument, as every lambda's is.
/// </summary>
internal sealed class KeptDelegateTargetEmitter(
    IUnlistedDelegateTargetEmitter inner,
    ITargetLayout layouts,
    IRuntimeObjectLayout objects,
    IManagedMethodFunctionTypeResolver functionTypes,
    IStructResultClassifier structResults) : IUnlistedDelegateTargetEmitter
{
    // The module has no table of its own (PatchModuleWriter), so the one it gets is its first.
    private const uint FunctionTable = 0;

    private readonly IUnlistedDelegateTargetEmitter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeObjectLayout _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IManagedMethodFunctionTypeResolver _functionTypes = functionTypes ?? throw new ArgumentNullException(nameof(functionTypes));
    private readonly IStructResultClassifier _structResults = structResults ?? throw new ArgumentNullException(nameof(structResults));

    public void Emit(IWasmInstructionWriter code, DelegateDispatch dispatch, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(dispatch);
        if (dispatch.Program.KeptTargetTypes.IsEmpty)
        {
            _inner.Emit(code, dispatch, functionIndices);
            return;
        }
        var signature = DelegateInvokeSignature.Of(dispatch.Invoke, _structResults);
        var invoke = _functionTypes.Resolve(dispatch.Invoke);
        EmitTarget(code, dispatch);
        code.Write(WasmInstruction.NoOperand(_layouts.Target.UsesMemory64 ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitCall(code, dispatch, signature, signature.WithoutDelegate(invoke), passesTarget: false);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
        EmitCall(code, dispatch, signature, invoke, passesTarget: true);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitCall(IWasmInstructionWriter code, DelegateDispatch dispatch, DelegateInvokeSignature signature, WasmFunctionType type, bool passesTarget)
    {
        if (signature.ReturnsValue) EmitLocal(code, 0);
        if (passesTarget) EmitTarget(code, dispatch);
        signature.EmitArguments(code, dispatch.Invoke, _structResults);
        EmitLocal(code, dispatch.DelegateLocal);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, checked((uint)_objects.DelegateMethodIdOffset))));
        var index = dispatch.Program.KeptTargetTypes.TakeWhile(candidate => !candidate.SameAs(type)).Count();
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.CallIndirect, WasmInstructionOperand.PrefixedPair((uint)index, FunctionTable)));
        signature.EmitKeep(code, dispatch.ResultLocal);
    }

    private void EmitTarget(IWasmInstructionWriter code, DelegateDispatch dispatch)
    {
        EmitLocal(code, dispatch.DelegateLocal);
        code.Write(WasmInstruction.WithOperand(
            _layouts.Target.UsesMemory64 ? WasmOpcodes.I64Load : WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(_layouts.Target.UsesMemory64 ? 3u : 2u, checked((uint)_objects.DelegateTargetOffset))));
    }

    private static void EmitLocal(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local)));
}
