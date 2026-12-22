// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IArrayLoopIdiomRewriter
{
    CilMethodBody Rewrite(CilMethodBody body);
}

// Roslyn's `for (...; j < end; j++) array[j] = value;` and
// `for (...; j < end; j++) destination[j] = source[j];` store one element per
// iteration. Ahead of the loop's entry jump, ArrayLoops.Fill or Copy does every
// iteration from j that stays within the arrays and sets j to where the loop
// goes on from: end, so the loop only tests, or the first iteration that
// throws, which the loop then runs as before. The loop so runs at most that
// one iteration: the entry jump becomes the test's opposite, which leaves
// unless that iteration runs, the body carries on past the loop, and the test
// goes, so the passes after this one see no loop there. Where another branch
// enters the test, the loop stays after the call. The loop body holds nothing but
// the store and the increment, so nothing else can change the arrays, the value
// or end; they are constants, arguments or locals other than j, and the
// elements are primitives. `j <= C` with a constant C below int.MaxValue ends
// at C + 1. When j starts at a constant and the arrays are locals of known
// lengths that hold every iteration, FillInBounds or CopyInBounds does them
// without checks.
internal sealed class ArrayLoopIdiomRewriter : IArrayLoopIdiomRewriter
{
    private readonly IKnownArrayLengthFinder _lengths;
    private readonly IBranchTargetFinder _targets;
    private readonly IBranchOperandCounter _entries;
    private readonly IArrayLoopIdiomMatcher _matcher;
    private readonly ILoopReplacementBuilder _replacements;
    private readonly bool _enabled;

    public ArrayLoopIdiomRewriter(
        IKnownArrayLengthFinder lengths,
        IBranchTargetFinder targets,
        IBranchOperandCounter entries,
        IArrayLoopIdiomMatcher matcher,
        ILoopReplacementBuilder replacements,
        bool enabled)
    {
        _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));
        _targets = targets ?? throw new ArgumentNullException(nameof(targets));
        _entries = entries ?? throw new ArgumentNullException(nameof(entries));
        _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
        _replacements = replacements ?? throw new ArgumentNullException(nameof(replacements));
        _enabled = enabled;
    }

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!_enabled || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.StoreArrayElement))
        {
            return body;
        }

        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var facts = new LoopFacts(_lengths.Find(body), _targets.Find(body.Instructions));
        var entries = _entries.Count(body.Instructions);
        List<CilInstruction>[]? replacements = null;
        for (var jump = 0; jump < instructions.Length; jump++)
        {
            if (instructions[jump] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var test } } ||
                !indices.TryGetValue(test, out var condition) || condition <= jump ||
                _matcher.Match(instructions, jump, condition, facts) is not { } call)
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var replacement in _replacements.Build(instructions, entries, jump, condition, call))
            {
                replacements[replacement.Index] = replacement.Instructions;
            }
        }
        // A call takes four arguments above whatever the jump leaves.
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with { MaxStack = body.MaxStack + 4 };
    }
}
