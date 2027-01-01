// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// A failed check stops a barebones program, also one that the System library writes as `throw new E(...)`, as the files it shares
// with NetWasm.CoreLib do. The exception and its texts are not made, so the check asks for no memory and no support of exceptions.
internal sealed class LibraryThrowStopper(IBranchTargetFinder branchTargets) : IMethodRewriteRule
{
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!CoreLibrary.Declares(body.Method.DeclaringType)) return body;
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        IReadOnlySet<int>? targets = null;
        for (var index = 0; index + 1 < body.Instructions.Length; index++)
        {
            if (body.Instructions[index].Operation != CilOperation.NewObject || body.Instructions[index + 1].Operation != CilOperation.Throw)
                continue;
            // An exception that another branch brings to the throw has nothing below it, and this one's null has what the constructor took.
            targets ??= _branchTargets.Find(body.Instructions);
            if (targets.Contains(body.Instructions[index + 1].Offset)) continue;
            rewritten ??= body.Instructions.ToBuilder();
            for (var text = index - 1; text >= 0 && body.Instructions[text].Operation == CilOperation.LoadString; text--)
                rewritten[text] = Null(body.Instructions[text]);
            rewritten[index] = Null(body.Instructions[index]);
            rewritten[index + 1] = body.Instructions[index + 1] with { Operand = new CilOperand.NeverRuns() };
        }
        // The null is there beside what the constructor took.
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable(), MaxStack = body.MaxStack + 1 };
    }

    private static CilInstruction Null(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() };
}
