// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

// A callee whose body has no ret can only leave by throwing, as upstream's ThrowHelper methods
// do. The call's fall-through is then dead, yet the control-flow graph joins it to the code after
// the call, so values that code reads stay live (and rooted) across the call and the cold path
// merges back into the hot one. A throw after the call ends the block the way an inline throw
// does; it never runs, so it lowers to Wasm's unreachable (CilOperand.NeverRuns) rather than to a
// throw of null: each cold path then ends in the call and unreachable alone, which Binaryen folds
// into one tail outside the loop that branches to it, where a shared null-reference throw would
// leave the call inside the loop. UnreachableInstructionRewriter, which runs later, removes what
// only the fall-through reached.
internal sealed class NonReturningCallRewriter(
    ICalledMethodResolver calledMethods,
    IReturningMethodClassifier returning) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IReturningMethodClassifier _returning = returning ?? throw new ArgumentNullException(nameof(returning));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);

        List<CilInstruction>[]? replacements = null;
        for (var index = 0; index < body.Instructions.Length - 1; index++)
        {
            var call = body.Instructions[index];
            if (call.Operation != CilOperation.Call ||
                body.Instructions[index + 1].Operation is CilOperation.Throw or CilOperation.Rethrow ||
                _calledMethods.Resolve(call) is not { } target ||
                _returning.Classify(target))
            {
                continue;
            }

            replacements ??= [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            if (target.Signature.ReturnType != CliValueKind.Void)
            {
                replacements[index].Add(Synthetic(CilOperation.Pop));
            }
            replacements[index].Add(Synthetic(CilOperation.LoadNull));
            replacements[index].Add(new(0, 1, CilOperation.Throw, new CilOperand.NeverRuns()));
        }

        // The null is there where the call may have left nothing.
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements) with { MaxStack = body.MaxStack + 1 };
    }

    private static CilInstruction Synthetic(CilOperation operation) => new(0, 1, operation, new CilOperand.None());
}
