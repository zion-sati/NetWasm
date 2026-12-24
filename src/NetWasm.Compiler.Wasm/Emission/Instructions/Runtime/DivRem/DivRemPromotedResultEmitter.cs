// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

// The quotient and the remainder are stored to the two scalar locals the result's promoted aggregate is.
internal sealed class DivRemPromotedResultEmitter(IDivRemGuardEmitter guards) : IDivRemPromotedResultEmitter
{
    private readonly IDivRemGuardEmitter _guards = guards ?? throw new ArgumentNullException(nameof(guards));

    public void Emit(DivRemOperation operation, TransientAggregateScalarLocals result, IWasmInstructionWriter code)
    {
        DivRemCode.Get(code, operation.Left);
        DivRemCode.Set(code, operation.SavedLeft);

        _guards.Emit(operation, code);

        DivRemCode.Get(code, operation.SavedLeft);
        DivRemCode.Get(code, operation.Right);
        code.Write(WasmInstruction.NoOperand(operation.DivideOpcode));
        DivRemCode.Set(code, result.First);

        DivRemCode.Get(code, operation.SavedLeft);
        DivRemCode.Get(code, result.First);
        DivRemCode.Get(code, operation.Right);
        code.Write(WasmInstruction.NoOperand(operation.MultiplyOpcode));
        code.Write(WasmInstruction.NoOperand(operation.SubtractOpcode));
        DivRemCode.Set(code, result.Second);
    }
}
