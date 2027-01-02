// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// The branch to withheld code stays and leads to a throw that never runs, which lowers to a trap: a value the analysis did not
// find stops the program there, where no handler catches it. An instruction that never ends stays too, with all it does before
// it throws, and its exception reaches the handlers it did. The code behind a stop is erased.
internal sealed class WithheldCodeCutter(IMethodRewriteRule unreachableCode) : IWithheldCodeCutter
{
    private readonly IMethodRewriteRule _unreachableCode = unreachableCode ?? throw new ArgumentNullException(nameof(unreachableCode));

    public CilMethodBody Cut(CilMethodBody body, ImmutableArray<int> arms, ImmutableArray<ValueEnding> rests)
    {
        ArgumentNullException.ThrowIfNull(body);
        var replaced = arms.ToHashSet();
        var followed = rests.ToDictionary(static rest => rest.Offset);
        List<CilInstruction>[] replacements =
        [
            .. body.Instructions.Select(instruction => new List<CilInstruction>(
            [
                .. replaced.Contains(instruction.Offset) ? Stop(instruction, null) : [],
                instruction,
                .. followed.TryGetValue(instruction.Offset, out var rest) ? StopAfter(instruction, rest) : [],
            ])),
        ];
        return _unreachableCode.Rewrite(RenumberedInstructions.Splice(body, replacements) with { MaxStack = body.MaxStack + 1 });
    }

    private static CilInstruction[] StopAfter(CilInstruction instruction, ValueEnding rest) => rest.LeavesValue
        ? [instruction with { Operation = CilOperation.Pop, Operand = new CilOperand.None() }, .. Stop(instruction, rest.Unmade)]
        : Stop(instruction, rest.Unmade);

    private static CilInstruction[] Stop(CilInstruction instruction, EntityKey? unmade) =>
    [
        instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() },
        instruction with { Operation = CilOperation.Throw, Operand = new CilOperand.NeverRuns { RuledOut = true, Unmade = unmade } },
    ];
}
