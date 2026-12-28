// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A delegate taken from the closure that keeps it, or made for it, and then popped is not asked for: every other reader makes
// it where the closure has none. A null takes its place on the stack.
internal sealed class UnreadClosureDelegateRewriter(IClosureDelegateCacheFinder caches) : IMethodRewriteRule
{
    private readonly IClosureDelegateCacheFinder _caches = caches ?? throw new ArgumentNullException(nameof(caches));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[]? kept = null;
        var sequence = new InstructionSequence(body.Instructions);
        foreach (var cache in _caches.Find(body))
        {
            var use = sequence.Next(cache.Next - 1);
            if (use == body.Instructions.Length || body.Instructions[use].Operation != CilOperation.Pop) continue;
            kept ??= [.. body.Instructions];
            for (var index = cache.Start; index < cache.Next; index++)
            {
                kept[index] = kept[index] with
                {
                    Operation = index == cache.Start ? CilOperation.LoadNull : CilOperation.Nop,
                    Operand = new CilOperand.None(),
                };
            }
        }
        return kept is null ? body : body with { Instructions = [.. kept] };
    }
}
