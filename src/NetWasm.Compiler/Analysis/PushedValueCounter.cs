// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A call leaves what its method returns, one value where the method is unknown; a leave, an endfinally and a return, whose
// effect CilStackEffects leaves to its callers, leave nothing.
internal sealed class PushedValueCounter(ICalledMethodResolver calledMethods) : IPushedValueCounter
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public int Count(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Call or CilOperation.CallVirtual =>
            _calledMethods.Resolve(instruction)?.Signature.ReturnType == CliValueKind.Void ? 0 : 1,
        CilOperation.CallIndirect =>
            ((CilOperand.CallSite)instruction.Operand).Signature.ReturnType == CliValueKind.Void ? 0 : 1,
        CilOperation.StoreRectangularArrayElement or CilOperation.Leave or CilOperation.EndFinally or CilOperation.Return => 0,
        _ => (CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction))?.Pushes ?? 1,
    };
}
