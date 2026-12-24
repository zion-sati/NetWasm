// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ConstructorCallReader : IConstructorCallReader
{
    public (ConstructorValue Receiver, bool PassesObject) Read(
        CilInstruction instruction, MethodInstanceModel callee, ConstructorBlockState state)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(callee);
        ArgumentNullException.ThrowIfNull(state);
        var stack = state.Stack;
        var arguments = callee.Signature.ArgumentCount(!callee.Definition.IsStatic && instruction.Operation != CilOperation.NewObject);
        var receiver = arguments > 0 ? stack[^arguments] : ConstructorValue.Other;
        var passesObject = stack.Skip(stack.Count - arguments).Any(static held => held != ConstructorValue.Other);
        stack.RemoveRange(stack.Count - arguments, arguments);
        if (instruction.Operation == CilOperation.NewObject || callee.Signature.ReturnType != CliValueKind.Void)
        {
            stack.Add(ConstructorValue.Other);
        }
        return (receiver, passesObject);
    }
}
