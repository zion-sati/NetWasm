// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

// In a program that edits add enums to, code that unboxes a number or an enum names its own type only and asks the runtime whether the
// object's is of the same number (type_shares_number). So an added enum has none of it written again, and the code does not say which
// number an enum is of. The runtime cannot tell of a native integer, and C# has no enum of one: that keeps the list of the program's enums. A struct has none.
internal sealed class EditedBoxedValueTypeValidator(
    IBoxedValueTypeValidator listing,
    IEnumNumberClassifier numbers,
    ITypeLayoutProvider typeLayouts,
    IStaticDataLayout staticData,
    IAddressInstructionEmitter addresses,
    IRuntimeImportResolver runtimeImports,
    IImplicitExceptionEmitter exceptions) : IBoxedValueTypeValidator
{
    private readonly IBoxedValueTypeValidator _listing = listing ?? throw new ArgumentNullException(nameof(listing));
    private readonly IEnumNumberClassifier _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly ITypeLayoutProvider _typeLayouts = typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly IStaticDataLayout _staticData = staticData ?? throw new ArgumentNullException(nameof(staticData));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Validate(IWasmInstructionWriter code, int objectLocal, CliTypeIdentity targetType, OptionalFunctionIndex throwFunction,
        RuntimeImportSelection runtime, ManagedExceptionKind mismatchException = ManagedExceptionKind.InvalidCast)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (!_numbers.IsEnumNumber(targetType))
        {
            _listing.Validate(code, objectLocal, targetType, throwFunction, runtime, mismatchException);
            return;
        }
        var target = _typeLayouts.GetObjectLayout(targetType).TypeId;
        LoadTypeId(code, objectLocal);
        code.Write(WasmInstruction.Constant(target, wide: false));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32NotEqual));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _addresses.Emit(code, _staticData.TypeTableAddress);
        LoadTypeId(code, objectLocal);
        code.Write(WasmInstruction.Constant(target, wide: false));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(RuntimeImportSymbol.TypeSharesNumber, runtime))));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _exceptions.Emit(code, mismatchException, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static void LoadTypeId(IWasmInstructionWriter code, int objectLocal)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)objectLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
    }
}
