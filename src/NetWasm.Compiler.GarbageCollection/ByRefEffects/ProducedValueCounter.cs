// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

internal sealed class ProducedValueCounter(IMethodRepository methods) : IProducedValueCounter
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public int Count(CilInstruction instruction) =>
        instruction.Operation switch
        {
            CilOperation.Call or CilOperation.CallVirtual =>
                CallSignature(instruction).ReturnType == CliValueKind.Void ? 0 : 1,
            CilOperation.CallIndirect =>
                ((CilOperand.CallSite)instruction.Operand).Signature.ReturnType ==
                CliValueKind.Void ? 0 : 1,
            CilOperation.Nop or CilOperation.Pop or CilOperation.Branch or
                CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or
                CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
                CilOperation.BranchIfGreaterThanSigned or
                CilOperation.BranchIfGreaterThanUnsigned or
                CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                CilOperation.BranchIfLessThanSigned or
                CilOperation.BranchIfLessThanUnsigned or
                CilOperation.BranchIfLessThanOrEqualSigned or
                CilOperation.BranchIfLessThanOrEqualUnsigned or
                CilOperation.StoreArgument or
                CilOperation.StoreLocal or CilOperation.StoreField or
                CilOperation.StoreStaticField or CilOperation.StoreObject or
                CilOperation.CopyObject or CilOperation.InitializeObject or
                CilOperation.CopyBlock or CilOperation.InitializeBlock or
                CilOperation.InitializeArrayData or
                CilOperation.StoreArrayElementReference or
                CilOperation.StoreArrayElement or
                CilOperation.StoreRectangularArrayElement or
                CilOperation.Constrained or CilOperation.Volatile or
                CilOperation.Readonly or CilOperation.Unaligned or
                CilOperation.Break or CilOperation.Throw or
                CilOperation.Rethrow or CilOperation.Leave or
                CilOperation.EndFinally or CilOperation.EndFilter or
                CilOperation.Return => 0,
            _ => 1,
        };

    private MethodSignatureModel CallSignature(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance method
            ? method.Value.Signature
            : _methods.GetMethod(((CilOperand.Entity)instruction.Operand).Key)
                .Signature;
}
