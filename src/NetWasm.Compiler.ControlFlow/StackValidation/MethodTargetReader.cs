// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class MethodTargetReader(IMethodRepository methods) : IMethodTargetReader
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public MethodTarget Read(CilInstruction instruction)
    {
        switch (instruction.Operand)
        {
            case CilOperand.Entity entity:
                var method = _methods.GetMethod(entity.Key);
                return new(method, method.Signature);
            case CilOperand.MethodInstance instance:
                return new(instance.Value.Definition, instance.Value.Signature);
            default:
                throw new InvalidOperationException("call instruction has no method operand");
        }
    }
}
