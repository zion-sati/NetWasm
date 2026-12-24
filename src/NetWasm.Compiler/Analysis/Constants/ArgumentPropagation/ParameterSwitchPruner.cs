// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The reader lowers a switch to a test per case (ILoweredSwitchTestReader), after the load of the value it switches on. On
// a parameter whose callers pass only some of the cases' values (one value included, which the fold's
// ConstantSwitchRewriter would also take once the load is that constant), the test for any
// other value never succeeds: its ldc.i4 becomes a pop and its bne.un a br to the next test, which leaves the stack as it
// was, and the case only that test reached becomes unreachable. Where every value the callers pass has a test in the
// chain, the last of those tests cannot fail, so its ldc.i4 becomes a pop and its bne.un a nop, and the default after
// the chain (string.Compare's OrdinalIgnoreCase for a caller passing Ordinal) becomes unreachable too. A test that
// anything but the one before it enters may see another value, so the chain stops there.
internal sealed class ParameterSwitchPruner(IBranchOperandCounter branches, ILoweredSwitchTestReader switchTests) : IParameterSwitchPruner
{
    private readonly IBranchOperandCounter _branches = branches ?? throw new ArgumentNullException(nameof(branches));
    private readonly ILoweredSwitchTestReader _switchTests = switchTests ?? throw new ArgumentNullException(nameof(switchTests));

    public Dictionary<int, CilInstruction> Prune(ImmutableArray<CilInstruction> instructions, int receiver, HashSet<ScalarConstant>?[] values)
    {
        var pruned = new Dictionary<int, CilInstruction>();
        if (!values.Any(static set => set is { Count: > 0 })) return pruned;
        var entries = _branches.Count(instructions);
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)values.Length ||
                values[index.Value - receiver] is not { Count: > 0 } set || !set.All(static value => value is ScalarConstant.Int32))
            {
                continue;
            }
            var covered = new HashSet<ScalarConstant>();
            var lastKept = -1;
            for (var test = position + 1;
                _switchTests.Read(instructions, test, entries, first: test == position + 1) is { } read;
                test += LoweredSwitchTest.Length)
            {
                var value = new ScalarConstant.Int32(read.Value);
                if (set.Contains(value))
                {
                    covered.Add(value);
                    lastKept = test;
                    continue;
                }
                pruned[test + 1] = instructions[test + 1] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                pruned[test + 2] = instructions[test + 2] with { Operation = CilOperation.Branch };
            }
            if (lastKept >= 0 && covered.Count == set.Count)
            {
                pruned[lastKept + 1] = instructions[lastKept + 1] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                pruned[lastKept + 2] = instructions[lastKept + 2] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
        }
        return pruned;
    }
}
