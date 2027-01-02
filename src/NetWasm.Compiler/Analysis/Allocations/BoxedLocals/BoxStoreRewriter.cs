// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// A box stored in a local after instructions that do nothing, as code moved away leaves them, is stored right where it is
// made.
internal sealed class BoxStoreRewriter(IBoxedStructReader boxes, INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var code = body.Instructions;
        var apart = Enumerable.Range(0, code.Length)
            .Where(box => code[box].Operation == CilOperation.Box && code[box + 1].Operation == CilOperation.Nop && _boxes.Read(code[box]) is not null)
            .Select(box => (Box: box, Store: Store(box))).Where(pair => code[pair.Store].Operation == CilOperation.StoreLocal).ToArray();
        if (apart.Length == 0) return body;
        var entered = _entries.Find(body);
        var rewritten = code.ToBuilder();
        foreach (var (box, store) in apart.Where(pair => !Enumerable.Range(pair.Box + 1, pair.Store - pair.Box).Any(index => entered.Contains(code[index].Offset))))
        {
            rewritten[box + 1] = code[store] with { Offset = code[box + 1].Offset, NextOffset = code[box + 1].NextOffset, SequencePointOffset = code[store].LineOffset };
            rewritten[store] = code[store] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }

        return rewritten.SequenceEqual(code) ? body : body with { Instructions = rewritten.ToImmutable() };

        int Store(int box)
        {
            var next = box + 1;
            while (code[next].Operation == CilOperation.Nop) next++;
            return next;
        }
    }
}
