// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ValueTypeAddressLoadSelector : IValueTypeAddressLoadSelector
{
    public CilOperation? Select(CilMethodBody body, CilInstruction instruction)
    {
        if (instruction.Operand is not CilOperand.Index operand)
        {
            return null;
        }

        if (instruction.Operation == CilOperation.LoadLocal)
        {
            if ((uint)operand.Value >= (uint)body.LocalSignatureTypes.Length ||
                body.LocalSignatureTypes[operand.Value].StackKind != CliValueKind.ValueType)
            {
                return null;
            }

            return CilOperation.LoadLocalAddress;
        }

        if (instruction.Operation != CilOperation.LoadArgument)
        {
            return null;
        }

        var parameterIndex = operand.Value;
        if (!body.Method.IsStatic)
        {
            // A value-type instance receiver is already represented as a managed
            // address. Reference-type receivers must retain their normal load.
            if (parameterIndex == 0)
            {
                return null;
            }
            parameterIndex--;
        }

        var signature = body.MethodInstance?.Signature ?? body.Method.Signature;
        if ((uint)parameterIndex >= (uint)signature.ParameterSignatureTypes.Length ||
            signature.ParameterSignatureTypes[parameterIndex].StackKind !=
                CliValueKind.ValueType)
        {
            return null;
        }

        return CilOperation.LoadArgumentAddress;
    }
}
