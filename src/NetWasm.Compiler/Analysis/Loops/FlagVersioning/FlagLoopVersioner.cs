// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FlagVersioning;

// A loop that asks flags it never sets gets a copy for where each of them is set, which has them as the constant 1, and is
// entered instead of the loop where they all are. The outermost such loop is copied, and nothing in it once more.
internal sealed class FlagLoopVersioner(IFlagLocalFinder flags, IVersionedLoopFinder loops, int copyBudget) : IMethodRewriteRule
{
    private readonly IFlagLocalFinder _flags = flags ?? throw new ArgumentNullException(nameof(flags));
    private readonly IVersionedLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var flags = _flags.Find(body);
        if (flags.Count == 0) return body;
        var code = body.Instructions;
        var indices = Enumerable.Range(0, code.Length).ToDictionary(index => code[index].Offset);
        List<CilInstruction>[]? replacements = null;
        var past = 0;
        foreach (var loop in _loops.Find(code, indices, copyBudget))
        {
            if (loop.Head < past || HoldsPartOfARegion(loop)) continue;
            var asked = flags.Where(flag => flag.Uses.Loads.Any(load => Holds(loop, load)) && !flag.Uses.Stores.Any(store => Holds(loop, store)))
                .Select(static flag => flag.Local).ToHashSet();
            if (asked.Count == 0) continue;
            replacements ??= [.. code.Select(static instruction => new List<CilInstruction> { instruction })];
            // Every way into a loop at its head goes through the tests, those back to it from its end too.
            replacements[loop.Condition == loop.Head ? loop.Head : loop.Head - 1] = Versioned(loop, asked);
            past = loop.Back + 1;
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        static bool Holds(ShapedLoop loop, int index) => index >= loop.Head && index <= loop.Back;

        // The copy of a loop with a protected block in it would need one of its own.
        bool HoldsPartOfARegion(ShapedLoop loop) => body.ExceptionRegions.Any(region =>
            (loop.Condition == loop.Head ? code[loop.Head].Offset < region.TryOffset : code[loop.Head].Offset <= region.TryOffset) &&
            region.TryOffset <= code[loop.Back].Offset);

        // The tests, the copy, and the jump into the loop as it was, or its first instruction, where a flag that is not set goes.
        List<CilInstruction> Versioned(ShapedLoop loop, HashSet<int> asked)
        {
            var fallsOut = ControlTransfers.FallsThrough(code[loop.Back]);
            var start = 2 * asked.Count + 1;
            var original = RenumberedInstructions.Local(start + loop.Back - loop.Head + (fallsOut ? 2 : 1));
            List<CilInstruction> list = [];
            foreach (var flag in asked)
            {
                list.Add(New(CilOperation.LoadLocal, new CilOperand.Index(flag)));
                list.Add(New(CilOperation.BranchIfFalse, original));
            }
            list.Add(New(CilOperation.Branch, RenumberedInstructions.Local(start + loop.Condition - loop.Head)));
            for (var index = loop.Head; index <= loop.Back; index++)
            {
                var instruction = code[index];
                list.Add(instruction.Operand switch
                {
                    CilOperand.BranchTarget { Offset: var target } when Holds(loop, indices[target]) =>
                        RenumberedInstructions.Copy(instruction, RenumberedInstructions.Local(start + indices[target] - loop.Head)),
                    CilOperand.Index { Value: var local } when instruction.Operation == CilOperation.LoadLocal && asked.Contains(local) =>
                        New(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                    _ => RenumberedInstructions.Copy(instruction, instruction.Operand) with { Suspends = instruction.Suspends },
                });
            }
            if (fallsOut) list.Add(New(CilOperation.Branch, new CilOperand.BranchTarget(code[loop.Back].NextOffset)));
            list.Add(code[loop.Condition == loop.Head ? loop.Head : loop.Head - 1]);
            return list;
        }
    }

    private static CilInstruction New(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
