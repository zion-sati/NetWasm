// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Vector128<T>.IsSupported of a closed T, and that of every other vector size, is a constant: whether vectors have lanes for T. Folding
// it before reachability drops the branch it guards at every optimization level, so the vector code of a generic method is not compiled
// for an element type that never takes it, and the scalar code is not compiled for one that never leaves it.
internal sealed class ClosedVectorSupportCallRewriter(ICalledMethodResolver calledMethods) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var call = body.Instructions[index];
            if (call.Operation != CilOperation.Call ||
                _calledMethods.Resolve(call) is not { Definition: { IsStatic: true, Name: "get_IsSupported" }, DeclaringType: var type } ||
                type.ContainsGenericParameters || !(CalledVectors.IsVector(type) || CalledVectors.IsWideVector(type)))
            {
                continue;
            }
            (rewritten ??= body.Instructions.ToBuilder())[index] = call with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(CalledVectors.HasSupportedElement(type) ? 1 : 0),
            };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.MoveToImmutable() };
    }
}
