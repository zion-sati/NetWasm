// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

// The argument factory's result; or each parameter: a reference from the argument root frame, a converted struct as the
// parameter takes it, anything else as it arrived.
internal sealed class AsyncExportArgumentEmitter(
    ITargetLayout layouts,
    IJavaScriptValueFrameEmitter valueFrames,
    IValueTypeArgumentConventionFactory argumentConventions) : IAsyncExportArgumentEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IJavaScriptValueFrameEmitter _valueFrames = valueFrames ?? throw new ArgumentNullException(nameof(valueFrames));
    private readonly IValueTypeArgumentConventionFactory _argumentConventions =
        argumentConventions ?? throw new ArgumentNullException(nameof(argumentConventions));

    public void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(functionIndices);
        if (export.ArgumentFactory is { } factory)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(factory))));
            return;
        }

        var signature = export.Method.Signature;
        for (var index = 0; index < signature.ParameterTypes.Length; index++)
        {
            if (frame.References.TryGetValue(index, out var reference))
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.ArgumentFrameLocal)));
                ManagedMemoryEmitter.EmitLoadBySize(code, _layouts.Target,
                    reference.Slot * _layouts.Target.ObjectReferenceSize, _layouts.Target.ObjectReferenceSize);
            }
            else if (frame.Converted?.Parameters.TryGetValue(index, out var value) == true)
            {
                _argumentConventions.Create(signature.ParameterSignatureTypes[index]).Emit(code,
                    writer => _valueFrames.Emit(writer, new JavaScriptValueFrameAddress(frame.ConvertedFrameLocal, value.Offset)), new());
            }
            else
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.ParameterLocals[index])));
            }
        }
    }
}
