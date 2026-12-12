// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The types a body declares for its arguments and return, and a call's callee's signature.
internal static class DeclaredTypes
{
    internal static MethodSignatureModel Signature(CilMethodBody body) => body.MethodInstance?.Signature ?? body.Method.Signature;

    // An argument's declared type; null for an instance method's this.
    internal static CliTypeIdentity? Argument(CilMethodBody body, int index)
    {
        var parameter = body.Method.IsStatic ? index : index - 1;
        return parameter < 0 ? null : Signature(body).ParameterSignatureTypes[parameter];
    }

    // The signature of the method a call, callvirt, newobj or ldftn names.
    internal static MethodSignatureModel Called(CilInstruction instruction, IMethodRepository methods) =>
        instruction.Operand is CilOperand.MethodInstance method
            ? method.Value.Signature
            : methods.GetMethod(((CilOperand.Entity)instruction.Operand).Key).Signature;
}
