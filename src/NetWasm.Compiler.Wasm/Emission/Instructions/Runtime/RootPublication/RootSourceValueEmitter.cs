// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class RootSourceValueEmitter(
    ITargetLayout layouts,
    IValueFrameAddressEmitter addresses,
    IStackStorageAnchorValueEmitter anchors,
    IRootSourceLocalFinder locals) : IRootSourceValueEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueFrameAddressEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IStackStorageAnchorValueEmitter _anchors = anchors ?? throw new ArgumentNullException(nameof(anchors));
    private readonly IRootSourceLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, RootSource source)
    {
        EmitValue(code, context, source);
        // An offset source is a reference field of a value held here: in a local's or an
        // argument's storage, or in an evaluation-stack value's temporary, never null.
        if (source.IsIndirect || source.Kind == RootSourceKind.Local &&
            !context.FilterEnvironment.Captures.ContainsKey(new(false, source.Index)) &&
            context.ValueLayout.SpilledScalarLocals.Contains(source.Index))
        {
            ManagedMemoryEmitter.EmitLoadBySize(
                code,
                _layouts.Target,
                source.IsIndirect ? source.ByteOffset : 0,
                _layouts.Target.ObjectReferenceSize);
        }
    }

    private void EmitValue(IWasmInstructionWriter code, MethodEmissionContext context, RootSource source)
    {
        if (source.Kind == RootSourceKind.StackStorageAnchor)
        {
            _anchors.Emit(code, context, source.Index);
            return;
        }
        CapturedSlot? slot = source.Kind switch
        {
            RootSourceKind.Argument or RootSourceKind.ManagedAddressArgument => new(true, source.Index),
            RootSourceKind.Local or RootSourceKind.ManagedAddressLocal => new(false, source.Index),
            _ => null,
        };
        if (slot is { } captured && context.FilterEnvironment.Captures.TryGetValue(captured, out var capture))
        {
            _addresses.Emit(code, context, capture.Offset);
            if (capture.Type.StackKind != CliValueKind.ValueType)
                ManagedMemoryEmitter.EmitLoadBySize(code, _layouts.Target, 0, _layouts.Target.AddressSize);
            return;
        }
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(checked((uint)_locals.Find(context, source)))));
    }
}
