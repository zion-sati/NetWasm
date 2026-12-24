// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The signature a body declares (its return type), and a call's callee's signature.
internal static class DeclaredTypes
{
    internal static MethodSignatureModel Signature(CilMethodBody body) => body.MethodInstance?.Signature ?? body.Method.Signature;

    // The signature of the method a call, callvirt, newobj or ldftn names.
    internal static MethodSignatureModel Called(CilInstruction instruction, IMethodRepository methods) =>
        instruction.Operand is CilOperand.MethodInstance method
            ? method.Value.Signature
            : methods.GetMethod(((CilOperand.Entity)instruction.Operand).Key).Signature;
}
