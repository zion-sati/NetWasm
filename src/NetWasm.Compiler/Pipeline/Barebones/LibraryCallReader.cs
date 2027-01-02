// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal sealed class LibraryCallReader(IMethodRepository methods) : ILibraryCallReader
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public string? MethodName(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual)) return null;
        var method = instruction.Operand switch
        {
            CilOperand.MethodInstance { Value.Definition: var definition } => definition,
            CilOperand.Entity { Key: var key } => _methods.GetMethod(key),
            _ => null,
        };
        return method is not null && CoreLibrary.Declares(method.DeclaringType) ? method.Name : null;
    }
}
