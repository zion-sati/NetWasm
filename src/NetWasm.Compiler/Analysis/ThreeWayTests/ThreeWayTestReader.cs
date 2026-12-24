// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

internal sealed class ThreeWayTestReader : IThreeWayTestReader
{
    // A body never ends in a value, so the instructions after one and after a constant exist.
    public ThreeWayTest? Read(ImmutableArray<CilInstruction> instructions, int[] blocks, int first)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        if (blocks[first] != blocks[first - 1])
        {
            return null;
        }
        if (instructions[first].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.Select)
        {
            return new(first, 0, instructions[first]);
        }
        return instructions[first] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } &&
            blocks[first + 1] == blocks[first] && TestsAgainst(instructions[first + 1].Operation)
            ? new(first + 1, constant, instructions[first + 1])
            : null;
    }

    // A branch on, or comparison of, a value against a constant.
    private static bool TestsAgainst(CilOperation operation) =>
        operation is CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
            CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned or
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
            CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned;
}
