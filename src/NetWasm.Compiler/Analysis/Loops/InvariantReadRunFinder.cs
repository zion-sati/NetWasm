// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IInvariantReadRunFinder
{
    // The invariant runs the loop's own instructions consume: each a field or static read, a reference read from an
    // array element, a type test, or a computation of such reads and constants that cannot throw, from slots the loop
    // never writes. Null when an instruction's stack effect is unknown. A run in claimed, by its first instruction,
    // which an enclosing loop moved, is an invariant value of its own.
    List<InvariantRun>? Find(ReadHoistingMethod method, RoslynLoop loop, LoopReadEffects effects, Dictionary<int, InvariantRun> claimed);
}

// Found in one pass that follows the evaluation stack: each value on it is the run that computed it, when that run is
// invariant and adjacent (IInvariantRunReader), and each instruction's effect on it comes from
// IBlockEndStackEffectResolver.
internal sealed class InvariantReadRunFinder(IInvariantRunReader runs, IBlockEndStackEffectResolver stackEffects) : IInvariantReadRunFinder
{
    private readonly IInvariantRunReader _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly IBlockEndStackEffectResolver _stackEffects = stackEffects ?? throw new ArgumentNullException(nameof(stackEffects));

    public List<InvariantRun>? Find(ReadHoistingMethod method, RoslynLoop loop, LoopReadEffects effects, Dictionary<int, InvariantRun> claimed)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(claimed);
        var instructions = method.Instructions;
        var stack = new List<InvariantRun?>();
        var candidates = new List<InvariantRun>();
        // Folding a branch can leave code after a jump that nothing lands on: it never runs, whatever it takes off the stack.
        var reached = true;
        for (var index = loop.Jump + 1; index <= loop.End; index++)
        {
            var instruction = instructions[index];
            if (method.Layout.Landings.Contains(instruction.Offset))
            {
                reached = true;
                // A value pushed before a landing cannot join one pushed after it.
                for (var slot = 0; slot < stack.Count; slot++)
                {
                    if (stack[slot] is { Worth: true } run) candidates.Add(run);
                    stack[slot] = null;
                }
                // A catch handler, a filter and a filter's handler begin with the exception alone on the stack.
                if (method.ExceptionEntries.Contains(instruction.Offset))
                {
                    stack.Clear();
                    stack.Add(null);
                }
            }
            if (!reached) continue;
            if (claimed.TryGetValue(index, out var moved))
            {
                stack.Add(InvariantRun.Moved(moved));
                index = moved.End;
                continue;
            }
            if (instruction.Operation == CilOperation.Nop) continue;
            if (_stackEffects.Resolve(instruction, stack.Count, method.Body.Method.Signature.ReturnType != CliValueKind.Void) is not var (pops, pushes) ||
                stack.Count < pops)
            {
                return null;
            }
            reached = ControlTransfers.FallsThrough(instruction);
            if (_runs.Read(method, index, stack, pops, effects) is { } value)
            {
                stack.RemoveRange(stack.Count - pops, pops);
                stack.Add(value);
                continue;
            }
            for (var slot = stack.Count - pops; slot < stack.Count; slot++)
            {
                if (stack[slot] is { Worth: true } run) candidates.Add(run);
            }
            stack.RemoveRange(stack.Count - pops, pops);
            for (var push = 0; push < pushes; push++) stack.Add(null);
        }
        return candidates;
    }
}
