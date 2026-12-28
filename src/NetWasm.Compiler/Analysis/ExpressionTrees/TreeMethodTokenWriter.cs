// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal sealed class TreeMethodTokenWriter : ITreeMethodTokenWriter
{
    public void Write(ImmutableArray<CilInstruction>.Builder instructions, int cast, MethodInstanceModel call)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(call);
        // A branch can lead to the token, the first of them, which becomes the call. A generic type's own token is second.
        var token = instructions[cast - 2].Operation == CilOperation.LoadTypeToken ? cast - 3 : cast - 2;
        instructions[token] = instructions[token] with { Operation = CilOperation.Call, Operand = new CilOperand.MethodInstance(call) };
        for (var index = token + 1; index <= cast; index++)
        {
            instructions[index] = instructions[index] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
    }
}
