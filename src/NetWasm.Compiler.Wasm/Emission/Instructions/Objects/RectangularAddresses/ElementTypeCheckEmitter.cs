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

internal sealed class ElementTypeCheckEmitter(
    ITypeLayoutProvider typeLayouts,
    IReadonlyPrefixReader prefixes,
    IConditionalExceptionEmitter throws) : IElementTypeCheckEmitter
{
    private readonly ITypeLayoutProvider _typeLayouts = typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly IReadonlyPrefixReader _prefixes = prefixes ?? throw new ArgumentNullException(nameof(prefixes));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));

    public void Emit(RectangularAddressSite site, IWasmInstructionWriter code)
    {
        var instruction = site.Instruction;
        if (instruction.Instruction.Operation != CilOperation.LoadRectangularArrayElementAddress ||
            site.ElementType.StackKind != CliValueKind.ManagedReference ||
            _prefixes.Read(instruction))
        {
            return;
        }

        AddressCode.Get(code, site.ArrayLocal);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.Constant(_typeLayouts.GetObjectLayout(site.ArrayType).TypeId, wide: false));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        _throws.Emit(code, ManagedExceptionKind.ArrayTypeMismatch, instruction.Context.ManagedThrowFunction);
    }
}
