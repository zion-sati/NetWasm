// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal sealed class InvariantExpressionReader(IExpressionStepper steps) : IInvariantExpressionReader
{
    private readonly IExpressionStepper _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    // The end (exclusive), value kind and stack height of the longest expression
    // that starts at first and ends before limit, or null when none with a branch does.
    public InvariantExpression? Read(InvariantExpressionScope scope, int first, int limit)
    {
        var instructions = scope.Body.Instructions;
        var walk = new ExpressionWalk();
        var height = 0;
        var candidates = new List<InvariantExpression>();
        for (var index = first; index < limit; index++)
        {
            if (walk.Pending.Remove(index, out var arriving))
            {
                if (walk.Reachable && !walk.State.Matches(arriving)) break;
                walk.State = walk.Reachable ? walk.State.Meet(arriving) : arriving;
                walk.Reachable = true;
            }
            // Code no path reaches, a landing for any branch from outside the run,
            // or a protected region's edge ends the expression. A branch from
            // before the run can land in it: the loop's own entry jump lands on the
            // test, where a run that began in the body may end. The copy moves the
            // run's instructions ahead of that jump, so a landing past the run's
            // first instruction would arrive where a value it pushed is missing.
            if (!walk.Reachable ||
                index > first && scope.Landings.FromOutside(index, first) ||
                index > first && scope.Boundaries.Contains(instructions[index].Offset))
            {
                break;
            }
            if (!_steps.Apply(scope, first, index, walk))
            {
                break;
            }
            // No instruction here holds more values within its step than before or after it.
            height = Math.Max(height, walk.State.Stack.Count);
            // The run so far is an expression when every path through it leaves
            // one scalar value and every branch in it has landed. Past an
            // unconditional jump, which lands at the end, the jump's state is the
            // only one that arrives.
            var next = index + 1;
            // Targets are keys, so every branch waiting lands at next when at most one waits, there.
            var pending = walk.Pending;
            if (walk.Branches > 0 && (pending.Count == 0 || pending.Count == 1 && pending.ContainsKey(next)) &&
                End(walk.Reachable ? walk.State : pending[next], walk.Reachable && pending.TryGetValue(next, out var atEnd) ? atEnd : null) is { } kind)
            {
                candidates.Add(new(next, kind, height));
            }
        }
        // The longest run whose temporaries nothing else touches.
        for (var candidate = candidates.Count - 1; candidate >= 0; candidate--)
        {
            if (scope.Accesses.Holds(instructions, first, candidates[candidate].Last)) return candidates[candidate];
        }
        return null;
    }

    // The value kind at the expression's end, from the path that reaches it and
    // a branch that also lands there; null unless each leaves the same single scalar.
    private static CliValueKind? End(ExpressionState state, ExpressionState? arriving)
    {
        if (state.Stack is not [var kind] || arriving is not null && !state.Matches(arriving))
        {
            return null;
        }
        return kind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 ? kind : null;
    }
}
