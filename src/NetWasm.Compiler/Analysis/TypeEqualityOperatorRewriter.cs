// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Type's == and != compare references (one Type object per type), so a call to either is the comparison itself: ceq,
// and ceq negated for !=. At every level, before inlining, so a comparison has one shape wherever it is found, as
// typeof(A) == typeof(B) folding and a type switch's fold read it.
internal sealed class TypeEqualityOperatorRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var call = body.Instructions[index];
            if (call.Operation != CilOperation.Call || Operator(call) is not { } equality)
            {
                continue;
            }
            replacements ??= [.. body.Instructions.Select(original => new List<CilInstruction> { original })];
            var compare = call with { Operation = CilOperation.CompareEqual, Operand = new CilOperand.None() };
            replacements[index] = equality
                ? [compare]
                :
                [
                    compare,
                    call with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(0) },
                    call with { Operation = CilOperation.CompareEqual, Operand = new CilOperand.None() },
                ];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // True for Type.op_Equality, false for Type.op_Inequality, null for any other call.
    private bool? Operator(CilInstruction call)
    {
        if (_calledMethods.Resolve(call) is not { } target ||
            !target.Definition.IsStatic ||
            target.Signature.ParameterTypes.Length != 2 ||
            _symbols.Format(target.Definition.DeclaringType) != "System.Type")
        {
            return null;
        }
        return target.Definition.Name switch
        {
            "op_Equality" => true,
            "op_Inequality" => false,
            _ => null,
        };
    }
}
