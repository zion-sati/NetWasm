// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// CIL switch decoding lowers each case to dup, ldc.i4 k, bne.un next, pop,
// br target, with a final pop before the default. When every case goes to
// one or two targets, as for `value is 1 or 3 or 5 or 7`, a range check and a
// bit test of a constant mask take the same branch in constant time, the way
// .NET 11's JIT folds a small set of constants.
internal sealed class SwitchBitTestRewriter(
    IBranchEntryCounter entryCounter,
    ISwitchChainSideEntryDetector sideEntries,
    ISwitchChainReplacementPlanner replacements) : IMethodRewriteRule
{
    // The mask is one int32.
    internal const int MaximumCases = 32;
    private const int CaseLength = LoweredSwitchChain.CaseLength;

    private readonly IBranchEntryCounter _entryCounter = entryCounter ?? throw new ArgumentNullException(nameof(entryCounter));
    private readonly ISwitchChainSideEntryDetector _sideEntries = sideEntries ?? throw new ArgumentNullException(nameof(sideEntries));
    private readonly ISwitchChainReplacementPlanner _replacements = replacements ?? throw new ArgumentNullException(nameof(replacements));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToArray();
        var entries = _entryCounter.Count(body);
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var changed = false;
        for (var start = 0; start < instructions.Length; start++)
        {
            var cases = LoweredSwitchChain.CaseCount(instructions, start);
            if (cases < 3 || cases > MaximumCases || _sideEntries.HasSideEntry(entries, instructions, start, cases))
            {
                continue;
            }
            var targets = Enumerable.Range(0, cases)
                .Select(index => LoweredSwitchChain.Target(instructions, start, index))
                .ToArray();
            var distinct = targets.Distinct().ToArray();
            if (distinct.Length > 2)
            {
                continue;
            }
            var end = start + cases * CaseLength;
            var replacement = _replacements.Plan(cases, targets, distinct, instructions[end], locals.Count);
            if (distinct.Length == 2)
            {
                locals.Add(CliValueKind.I4);
                localTypes.Add(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
            }
            // The final pop stays for the out-of-range path of a bit test; a range check alone consumes the value.
            var span = distinct.Length == 1 ? cases * CaseLength + 1 : cases * CaseLength;
            for (var index = 0; index < span; index++)
            {
                var original = instructions[start + index];
                instructions[start + index] = index < replacement.Length
                    ? original with { Operation = replacement[index].Operation, Operand = replacement[index].Operand }
                    : original with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
            changed = true;
            start = end;
        }
        return changed
            ? body with
            {
                Instructions = [.. instructions],
                Locals = locals.ToImmutable(),
                LocalSignatureTypes = localTypes.ToImmutable(),
            }
            : body;
    }
}
