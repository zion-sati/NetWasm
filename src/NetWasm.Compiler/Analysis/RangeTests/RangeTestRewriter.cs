// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RangeTests;

// `c >= '0' && c <= '9'` is one comparison: less '0', the digits are 0 to 9 and every other value, a lower one included, which
// wraps around, is larger than 9 without a sign. .NET's JIT compiles it so too. The two comparisons are read where the
// condition merging and the selects left them, side by side, so nothing runs in between.
//
// It runs last: the loop rules read the two comparisons themselves, at the width of an array's elements, which a subtraction
// of 32 bits would hide, and the bounds and null checks are proved from what each comparison says. The one comparison never
// takes more instructions than the two, so it stands where they stood, nops filling the rest: every other instruction keeps its
// offset, and the proofs hold.
internal sealed class RangeTestRewriter(IRangeTestReader tests, IBranchEntryCounter entries, IBodyProofCarrier proofs) : IMethodRewriteRule
{
    private readonly IRangeTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IBodyProofCarrier _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        IReadOnlyDictionary<int, int> entries = ImmutableDictionary<int, int>.Empty;
        var next = 0;
        for (var last = 0; last < body.Instructions.Length; last++)
        {
            // A comparison between two others is read with the first of them.
            if (_tests.Read(body, last) is not { } test || test.First < next) continue;
            if (rewritten is null)
            {
                rewritten = body.Instructions.ToBuilder();
                entries = _entries.Count(body);
            }
            if (InstructionSpans.Entered(body.Instructions, entries, test.First + 1, last + 1)) continue;
            Replace(rewritten, test);
            next = last + 1;
        }
        return next == 0 ? body : _proofs.Carry(body, body with { Instructions = rewritten!.DrainToImmutable() });
    }

    private static void Replace(ImmutableArray<CilInstruction>.Builder instructions, RangeTest test)
    {
        var place = test.Last;
        void Put(CilOperation operation, CilOperand? operand = null)
        {
            instructions[place] = instructions[place] with { Operation = operation, Operand = operand ?? new CilOperand.None() };
            place--;
        }
        void Constant(Int128 value)
        {
            if (test.Kind == CliValueKind.I4) Put(CilOperation.LoadInt32, new CilOperand.ConstantI4(unchecked((int)value)));
            else Put(CilOperation.LoadInt64, new CilOperand.ConstantI8(unchecked((long)value)));
        }

        // From the last instruction back.
        var end = instructions[test.Last];
        var last = test.Range.High - test.Range.Low;
        if (end.Operand is CilOperand.BranchTarget) Put(test.Inside ? CilOperation.BranchIfLessThanUnsigned : CilOperation.BranchIfGreaterThanUnsigned, end.Operand);
        else Put(test.Inside ? CilOperation.CompareLessThanUnsigned : CilOperation.CompareGreaterThanUnsigned);
        Constant(test.Inside ? last + 1 : last);
        if (test.Range.Low != 0)
        {
            Put(CilOperation.Subtract);
            Constant(test.Range.Low);
        }
        Put(test.Load.Operation, test.Load.Operand);
        while (place >= test.First) Put(CilOperation.Nop);
    }
}
