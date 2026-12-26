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
// find stops the program there, where no handler catches it. The code behind the stop is erased.
internal sealed class WithheldCodeCutter(IMethodRewriteRule unreachableCode) : IWithheldCodeCutter
{
    private readonly IMethodRewriteRule _unreachableCode = unreachableCode ?? throw new ArgumentNullException(nameof(unreachableCode));

    public CilMethodBody Cut(CilMethodBody body, ImmutableArray<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(body);
        var stops = offsets.ToHashSet();
        List<CilInstruction>[] replacements =
        [
            .. body.Instructions.Select(instruction => stops.Contains(instruction.Offset)
                ? new List<CilInstruction>
                {
                    instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() },
                    instruction with { Operation = CilOperation.Throw, Operand = new CilOperand.NeverRuns { RuledOut = true } },
                    instruction,
                }
                : [instruction]),
        ];
        return _unreachableCode.Rewrite(RenumberedInstructions.Splice(body, replacements) with { MaxStack = body.MaxStack + 1 });
    }
}
