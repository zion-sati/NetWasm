// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// Where paths join with a box from one of them on the stack and store it, each path stores its own value instead, so the box
// is stored right where it is made.
internal sealed class JoinedBoxStoreRewriter(IBoxedStructReader boxes, IBranchEntryCounter entries) : IMethodRewriteRule
{
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var code = body.Instructions;
        if (!code.Any(instruction => _boxes.Read(instruction) is not null)) return body;
        var entered = _entries.Count(body);
        var branches = Enumerable.Range(0, code.Length).Where(index => code[index].Operation == CilOperation.Branch)
            .ToLookup(index => ((CilOperand.BranchTarget)code[index].Operand).Offset);
        List<CilInstruction>[]? replacements = null;
        foreach (var ways in branches)
        {
            var join = code.BinarySearch(code[0] with { Offset = ways.Key }, ByOffset);
            // A conditional branch leaves no place for a store, and a protected block is entered with nothing on the stack.
            if (code[join].Operation != CilOperation.StoreLocal || ways.Count() != entered[ways.Key] || !ways.Append(join).Any(way => Boxed(way))) continue;
            replacements ??= [.. code.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var way in ways) replacements[way].Insert(0, code[join]);
            if (ControlTransfers.FallsThrough(code[join - 1])) replacements[join - 1].Add(code[join]);
            // Only its own instruction goes: the store of a join right after this one may have come here.
            replacements[join].Remove(code[join]);
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        bool Boxed(int way)
        {
            for (way--; way > 0 && code[way].Operation == CilOperation.Nop; way--) { }
            return _boxes.Read(code[way]) is not null;
        }
    }

    private static readonly Comparer<CilInstruction> ByOffset = Comparer<CilInstruction>.Create(static (one, other) => one.Offset.CompareTo(other.Offset));
}
