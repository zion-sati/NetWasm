// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class RootValueEmitter(
    ITargetLayout layouts,
    IPromotedRootLaneFinder lanes,
    IRootSourceValueEmitter sources) : IRootValueEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IPromotedRootLaneFinder _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
    private readonly IRootSourceValueEmitter _sources = sources ?? throw new ArgumentNullException(nameof(sources));

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, RootSource? source)
    {
        if (source is not { } root)
        {
            EmitNull(code);
            return;
        }
        if (_lanes.Find(request, root) is { } lane)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)lane)));
            return;
        }
        _sources.Emit(code, request.Context, root);
    }

    private void EmitNull(IWasmInstructionWriter code)
    {
        if (_layouts.Target.UsesMemory64) code.Write(WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(0)));
        else code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
    }
}
