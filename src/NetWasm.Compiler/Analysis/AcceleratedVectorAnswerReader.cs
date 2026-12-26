// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class AcceleratedVectorAnswerReader(ISymbolFormatter symbols, ICalleeMethodBodyReader calleeBodies) : IAcceleratedVectorAnswerReader
{
    private static readonly HashSet<string> AcceleratedVectorTypes = new(StringComparer.Ordinal)
    {
        "System.Numerics.Vector", "System.Runtime.Intrinsics.Vector64", "System.Runtime.Intrinsics.Vector128",
        "System.Runtime.Intrinsics.Vector256", "System.Runtime.Intrinsics.Vector512",
    };

    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ?? throw new ArgumentNullException(nameof(calleeBodies));

    public int? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        // A program's own Vector128 answers what it was written to answer, not what CoreLib's getter does.
        if (method.Definition.Name != "get_IsHardwareAccelerated" || !CoreLibrary.Declares(method.Definition.DeclaringType) ||
            !AcceleratedVectorTypes.Contains(_symbols.Format(method.Definition.DeclaringType)) ||
            !method.Signature.ParameterTypes.IsEmpty || !_calleeBodies.TryReadMethodBody(method, out var body))
        {
            return null;
        }
        // The getter's own constant, as the inliner takes it.
        var instructions = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        return instructions is [{ Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } }, { Operation: CilOperation.Return }]
            ? value
            : null;
    }
}
