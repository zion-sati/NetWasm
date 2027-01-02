// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// ldtoken M, the declaring type's token when that is generic, MethodBase.GetMethodFromHandle and a cast to MethodInfo.
internal sealed class TreeMethodReader(ICalledMethodResolver calledMethods, ISymbolFormatter symbols) : ITreeMethodReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel? Read(ImmutableArray<CilInstruction> instructions, int index)
    {
        if (index < 3 || instructions[index - 1].Operation != CilOperation.CastClass || !IsMethodFromHandle(instructions[index - 2]))
        {
            return null;
        }
        var token = instructions[index - 3].Operation == CilOperation.LoadTypeToken ? index - 4 : index - 3;
        return token >= 0 && instructions[token] is { Operation: CilOperation.LoadMethodToken, Operand: CilOperand.MethodInstance { Value: var method } }
            ? method
            : null;
    }

    private bool IsMethodFromHandle(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { Definition: { Name: "GetMethodFromHandle" } method } &&
        _symbols.Format(method.DeclaringType) == "System.Reflection.MethodBase";
}
