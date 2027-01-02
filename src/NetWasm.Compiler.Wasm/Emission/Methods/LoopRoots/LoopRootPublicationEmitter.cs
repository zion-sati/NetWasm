// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

internal sealed class LoopRootPublicationEmitter(ITargetLayout layouts, IRootSourceLocalFinder locals) : ILoopRootPublicationEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRootSourceLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));

    public void Emit(IWasmInstructionWriter code, StructuredRegion loop, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(context);
        if (!context.LoopRoots.ByRegion.TryGetValue(loop, out var publication)) return;
        foreach (var root in publication.Roots)
        {
            Get(code, context.RootFrame);
            Get(code, _locals.Find(context, root.Source));
            ManagedMemoryEmitter.EmitStoreBySize(code, _layouts.Target,
                checked(root.Slot * _layouts.Target.ObjectReferenceSize), _layouts.Target.ObjectReferenceSize);
        }
    }

    private static void Get(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local)));
}
