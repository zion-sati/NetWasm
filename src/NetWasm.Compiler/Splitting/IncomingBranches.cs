// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

internal interface IIncomingBranches
{
    // Whether an instruction outside first up to (not including) last branches to one after first, up to and including
    // last: another way into the code that computes a call's arguments, such as a conditional's other arm.
    bool EnteredFromOutside(int first, int last);
}

internal interface IIncomingBranchesFactory
{
    // The branches into each instruction of a method body, read once.
    IIncomingBranches Create(ImmutableArray<CilInstruction> instructions);
}

internal sealed class IncomingBranchesFactory : IIncomingBranchesFactory
{
    public IIncomingBranches Create(ImmutableArray<CilInstruction> instructions) => new IncomingBranches(instructions);
}

/// <summary>
/// The branches into each instruction of one method body (branch, leave and switch targets), read once per body, so
/// asking whether a stretch of the body is entered from outside costs only that stretch's length.
/// </summary>
internal sealed class IncomingBranches : IIncomingBranches
{
    // For each instruction, the lowest and highest index of an instruction that branches to it; none when the first is
    // past the last.
    private readonly int[] _lowest;
    private readonly int[] _highest;

    public IncomingBranches(ImmutableArray<CilInstruction> instructions)
    {
        _lowest = new int[instructions.Length];
        _highest = new int[instructions.Length];
        Array.Fill(_lowest, int.MaxValue);
        Array.Fill(_highest, -1);
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        for (var source = 0; source < instructions.Length; source++)
        {
            switch (instructions[source].Operand)
            {
                case CilOperand.BranchTarget { Offset: var offset }:
                    Add(indices, offset, source);
                    break;
                case CilOperand.SwitchTargets { Offsets: var offsets }:
                    foreach (var offset in offsets) Add(indices, offset, source);
                    break;
            }
        }
    }

    public bool EnteredFromOutside(int first, int last)
    {
        for (var index = Math.Max(first + 1, 0); index <= last; index++)
        {
            if (_lowest[index] < first || _highest[index] >= last) return true;
        }
        return false;
    }

    private void Add(Dictionary<int, int> indices, int offset, int source)
    {
        if (!indices.TryGetValue(offset, out var target)) return;
        _lowest[target] = Math.Min(_lowest[target], source);
        _highest[target] = Math.Max(_highest[target], source);
    }
}
