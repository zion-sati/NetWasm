// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal sealed class ArrayDataPointerEmitter(ITargetLayout layouts, IRuntimeObjectLayout objects) : IArrayDataPointerEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeObjectLayout _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public void Emit(IWasmInstructionWriter code, int arrayLocal)
    {
        AddressCode.Get(code, arrayLocal);
        ManagedMemoryEmitter.EmitReferenceLoad(code, _layouts.Target, _objects.ArrayDataPointerOffset);
    }
}
