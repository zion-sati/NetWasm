// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal sealed class GuardStatementWriter(IGuardComparisonReader comparisons) : IGuardStatementWriter
{
    // No local has this index or one below it, and the one above it is what the body parser takes for no walking reference.
    private const int FirstLocal = -2;

    private readonly IGuardComparisonReader _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public GuardStatements Write(CilInstruction[] body, IReadOnlyList<LoopGuard> guards)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(guards);
        var statements = new List<CilInstruction>();
        var compared = new List<GuardComparison>();
        var (start, always) = (0, 0);
        foreach (var guard in guards)
        {
            foreach (var comparison in _comparisons.Read(body, start, guard))
            {
                var local = new CilOperand.Index(FirstLocal - compared.Count);
                statements.Add(Instruction(CilOperation.LoadLocal, local));
                statements.AddRange(body.AsSpan(comparison.Start..comparison.End));
                if (comparison.AgainstZero) statements.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
                statements.Add(Instruction(CilOperation.Subtract, new CilOperand.None()));
                statements.Add(Instruction(CilOperation.Add, new CilOperand.None()));
                statements.Add(Instruction(CilOperation.StoreLocal, local));
                compared.Add(comparison);
            }
            if (start == 0) always = compared.Count;
            start = guard.Branch + 1;
        }
        return new(statements, compared, [.. compared.Select(static (_, index) => FirstLocal - index)], always);
    }
}
