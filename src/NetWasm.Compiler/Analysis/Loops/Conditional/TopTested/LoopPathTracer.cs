// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

// The loop's code lies between the jump and the branch after its start that goes back there: code the path leaves
// that for, or that ends in a throw, is an exit.
internal sealed class LoopPathTracer : ILoopPathTracer
{
    // foreach over a list takes about half of this; more would not fold into lanes.
    private const int MaximumLength = 96;

    public IReadOnlyList<LoopStep>? Trace(CilMethodBody method, BranchEntries entries, int jump)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(entries);
        var instructions = method.Instructions;
        var header = entries.Indices[Target(instructions[jump])];
        var (first, last) = (jump + 1, Last(instructions, entries, jump + 1, header));
        if (header < first || last < 0 || Entries(instructions, entries, first, last) != 1) return null;
        var returns = Returning(instructions, entries, first, last, header);
        var steps = new List<LoopStep>();
        var position = header;
        do
        {
            var instruction = instructions[position];
            if (instruction.Operation == CilOperation.Nop)
            {
                position++;
            }
            else if (instruction.Operation == CilOperation.Branch)
            {
                position = entries.Indices[Target(instruction)];
            }
            else if (instruction.Operand is CilOperand.BranchTarget { Offset: var offset })
            {
                var target = entries.Indices[offset];
                var (taken, next) = (Returns(target), Returns(position + 1));
                // Both ways come back: the one taken must go straight there.
                if (taken && next && Destination(instructions, entries, target, header) != header) return null;
                steps.Add(new LoopStep(instruction, Exits: taken != next, Taken: next));
                position = next ? position + 1 : target;
            }
            else
            {
                steps.Add(new LoopStep(instruction));
                position++;
            }
            // Only a path into a loop inside this one gets longer than the code it runs.
            if (!Returns(position) || steps.Count > last - first + 1) return null;
        }
        while (position != header);
        return steps;

        bool Returns(int index) => index >= first && index <= last && returns[index - first];
    }

    // The first unconditional branch from start on back to start or the code before it, or else the last conditional one, of a
    // loop that goes back where its last test holds; -1 for none near.
    // A branch to code ahead of first belongs to a loop around this one. Taken for this one's, it would only add code no path from
    // start comes back through, and so branches from elsewhere that keep the loop as it is.
    private static int Last(ImmutableArray<CilInstruction> instructions, BranchEntries entries, int first, int start)
    {
        var tested = -1;
        for (var index = start; index < instructions.Length && index < first + MaximumLength; index++)
        {
            if (instructions[index].Operand is not CilOperand.BranchTarget { Offset: var offset } ||
                entries.Indices[offset] is var target && (target < first || target > start))
            {
                continue;
            }
            if (instructions[index].Operation == CilOperation.Branch) return index;
            tested = index;
        }
        return tested;
    }

    // The branches from elsewhere into the code.
    private static int Entries(ImmutableArray<CilInstruction> instructions, BranchEntries entries, int first, int last)
    {
        var count = 0;
        for (var index = first; index <= last; index++)
        {
            count += entries.Branches.GetValueOrDefault(instructions[index].Offset);
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var offset } &&
                entries.Indices[offset] is var target && target >= first && target <= last)
            {
                count--;
            }
        }
        return count;
    }

    // Whether each instruction can come back to the start. Each round but the last finds one more, so there are at most
    // as many as instructions, which MaximumLength bounds.
    private static bool[] Returning(ImmutableArray<CilInstruction> instructions, BranchEntries entries, int first, int last, int header)
    {
        var returns = new bool[last - first + 1];
        returns[header - first] = true;
        bool changed;
        do
        {
            changed = false;
            for (var index = last; index >= first; index--)
            {
                if (returns[index - first] || !Leads(index)) continue;
                returns[index - first] = changed = true;
            }
        }
        while (changed);
        return returns;

        bool Leads(int index)
        {
            var instruction = instructions[index];
            return instruction.Operand is CilOperand.BranchTarget { Offset: var offset } && Returns(entries.Indices[offset]) ||
                instruction.Operation is not (CilOperation.Branch or CilOperation.Leave or CilOperation.Return or CilOperation.Throw) && Returns(index + 1);
        }

        bool Returns(int index) => index >= first && index <= last && returns[index - first];
    }

    // Where the code at index goes without doing anything, as far as the loop's start. A cycle of empty branches is no loop anything enters to leave;
    // each is followed once.
    private static int Destination(ImmutableArray<CilInstruction> instructions, BranchEntries entries, int index, int header)
    {
        for (var followed = 0; followed < MaximumLength && index != header; followed++)
        {
            if (instructions[index].Operation == CilOperation.Branch) index = entries.Indices[Target(instructions[index])];
            else if (instructions[index].Operation == CilOperation.Nop) index++;
            else break;
        }
        return index;
    }

    private static int Target(CilInstruction branch) => ((CilOperand.BranchTarget)branch.Operand).Offset;
}
