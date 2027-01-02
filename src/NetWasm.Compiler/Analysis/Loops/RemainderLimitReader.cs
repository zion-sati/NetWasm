// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// `for (; i <= n - 4; i += 4) ...; for (; i < n; i++) ...`: the first loop ends where i is above n - 4, so the second has
// three iterations at most, though the range of neither i nor n says so. Read back from the jump to the second loop's test to
// the first loop's, which falls through into code that nothing else branches into and that stores to neither.
internal sealed class RemainderLimitReader(
    CilMethodBody body, Lazy<IComparedValueRanges> ranges, INonFallthroughEntryFinder entries, IAddressTakenVariableFinder addresses) : IIterationLimitReader
{
    private readonly CilMethodBody _body = body ?? throw new ArgumentNullException(nameof(body));
    private readonly Lazy<IComparedValueRanges> _ranges = ranges ?? throw new ArgumentNullException(nameof(ranges));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IAddressTakenVariableFinder _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public long? Read(int jump, int test)
    {
        var code = _body.Instructions.AsSpan();
        var goesOn = test;
        while (code[goesOn].Operand is not CilOperand.BranchTarget) goesOn++;
        if (Included(code[goesOn].Operation) is not { } last) return null;
        // The counter, then the end.
        var compared = new List<CilInstruction>();
        foreach (var instruction in code[test..goesOn])
        {
            if (instruction.Operation != CilOperation.Nop) compared.Add(instruction);
        }
        var ended = jump - 1;
        while (ended >= 0 && code[ended].Operand is not CilOperand.BranchTarget) ended--;
        // The same two, with a number and its subtraction behind them. A constant worked out here has left instructions that do nothing.
        var first = ended;
        var whole = new List<CilInstruction>();
        while (whole.Count < compared.Count + 2 && --first >= 0)
        {
            if (code[first].Operation != CilOperation.Nop) whole.Insert(0, code[first]);
        }
        if (first < 0 || Included(code[ended].Operation) is not { } lastWhole || !Same(compared, whole) ||
            whole[^2] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 and var taken } } ||
            whole[^1].Operation != CilOperation.Subtract)
        {
            return null;
        }
        var arriving = _entries.Find(_body);
        for (var index = first + 1; index <= jump; index++)
        {
            if (arriving.Contains(code[index].Offset)) return null;
        }
        var read = new HashSet<(bool Argument, int Index)>();
        foreach (var instruction in compared)
        {
            if (Variable(instruction, CilOperation.LoadLocal, CilOperation.LoadArgument) is { } variable) read.Add(variable);
            else if (instruction.Operation is not (CilOperation.LoadArrayLength or CilOperation.ConvertInt32)) return null;
        }
        for (var index = ended + 1; index < jump; index++)
        {
            if (Variable(code[index], CilOperation.StoreLocal, CilOperation.StoreArgument) is { } stored && read.Contains(stored)) return null;
        }
        // n - 4 that wrapped lies above the highest int less 4, and then says nothing of n.
        return _addresses.Find(_body.Instructions).Overlaps(read) || _ranges.Value.Find(ended) is not { } values || values.Right.High > int.MaxValue - taken
            ? null
            : taken - lastWhole + last;
    }

    // One more when the last number compared is one the loop runs for, or null for another branch.
    private static int? Included(CilOperation goesOn) => goesOn switch
    {
        CilOperation.BranchIfLessThanSigned => 0,
        CilOperation.BranchIfLessThanOrEqualSigned => 1,
        _ => null,
    };

    // Whether whole starts with what is compared.
    private static bool Same(List<CilInstruction> compared, List<CilInstruction> whole)
    {
        for (var index = 0; index < compared.Count; index++)
        {
            if (compared[index].Operation != whole[index].Operation || !compared[index].Operand.Equals(whole[index].Operand)) return false;
        }
        return true;
    }

    private static (bool Argument, int Index)? Variable(CilInstruction instruction, CilOperation local, CilOperation argument) =>
        instruction.Operand is CilOperand.Index { Value: var index } && (instruction.Operation == local || instruction.Operation == argument)
            ? (instruction.Operation == argument, index)
            : null;
}
