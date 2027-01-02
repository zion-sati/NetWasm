// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// SpanHelpers.Memmove tests its length at run time before it copies: blocks that overlap through memory.copy, up to 16
// bytes in two chunks, and more through memory.copy, which the speed presets run inline in chunks of up to 128 bytes
// (SmallBlockEmitter). Desktop .NET unrolls a call whose length the JIT knows, up to 128 bytes. Such a call here
// becomes cpblk, which takes the same operands and copies as memory.copy does, reading every
// chunk before it writes one, so blocks that overlap copy as Memmove copies them; the constant then folds the chunks to
// its own. A length of 1 to 3 bytes stays a call: Memmove copies the first byte with an access that throws at address 0,
// and cpblk checks nothing. From 4 bytes on, Memmove reads and writes unaligned, which checks nothing either. Only where
// the target inlines small blocks: elsewhere cpblk is memory.copy, which the host runs out of line, slower than Memmove's
// own copy of up to 16 bytes.
internal sealed class KnownLengthMemmoveRewriter(IKnownLengthCallFinder calls, bool enabled) : IMethodRewriteRule
{
    internal const int MaximumLength = 128;

    // The shortest length Memmove copies without a checked access.
    internal const int UncheckedLength = 4;

    private readonly IKnownLengthCallFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled) return body;
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        // SpanHelpers.Memmove(ref byte, ref byte, nuint), which Buffer.Memmove calls for elements without references.
        foreach (var (call, length) in _calls.Find(body, "Memmove"))
        {
            if (length is not (0 or >= UncheckedLength and <= MaximumLength)) continue;
            rewritten ??= body.Instructions.ToBuilder();
            rewritten[call] = body.Instructions[call] with { Operation = CilOperation.CopyBlock, Operand = new CilOperand.None() };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.MoveToImmutable() };
    }
}
