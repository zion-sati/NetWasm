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

internal sealed class RankOneAddressEmitter(
    IEvaluationStackLocalReader locals,
    IRankOneIndexNormalizer normalizer,
    IRuntimeObjectLayout objects,
    IConditionalExceptionEmitter throws,
    IArrayDataPointerEmitter data,
    IElementSizeReader sizes,
    IScaledOffsetEmitter offsets) : IRankOneAddressEmitter
{
    private readonly IEvaluationStackLocalReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IRankOneIndexNormalizer _normalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
    private readonly IRuntimeObjectLayout _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));
    private readonly IArrayDataPointerEmitter _data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly IElementSizeReader _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));
    private readonly IScaledOffsetEmitter _offsets = offsets ?? throw new ArgumentNullException(nameof(offsets));

    public void Emit(RectangularAddressSite site, IWasmInstructionWriter code)
    {
        var context = site.Instruction.Context;
        var indexLocal = _locals.Read(context, site.ArraySlot + 1, CliValueKind.I4);
        _normalizer.Emit(code, site.ArrayLocal, indexLocal);

        AddressCode.Get(code, indexLocal);
        AddressCode.Get(code, site.ArrayLocal);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, (uint)_objects.ArrayLengthOffset)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32GreaterThanOrEqualUnsigned));
        _throws.Emit(code, ManagedExceptionKind.IndexOutOfRange, context.ManagedThrowFunction);

        _data.Emit(code, site.ArrayLocal);
        _offsets.Emit(code, indexLocal, _sizes.Read(site.ElementType));
    }
}
