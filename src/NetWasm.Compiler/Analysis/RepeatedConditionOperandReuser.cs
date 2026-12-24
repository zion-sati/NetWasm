// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A chain of comparisons of the same operands reads them once. `if (m_value < value) return -1; if (m_value > value)
// return 1; return 0;`, the integer types' CompareTo, reads m_value through `this` for each comparison. Where the side
// of a conditional branch that only the branch reaches starts by computing the branch's operands again with the same
// instructions, and then branches on them, nothing has run between the two computations but the branch, which writes
// nothing: the second finds the values the first found, and its reads can trap only where the first's already did. The
// first computation's values go to new locals, and every comparison of the chain loads them.
//
// The comparisons then read locals only, which a condition must for ConditionalSelectRewriter to compute it after its
// arms, so a chain whose arms are constants becomes one expression of selects, as RyuJIT if-converts it: a binary
// search's comparison is taken either way at random, and a branch on it mispredicts.
internal sealed class RepeatedConditionOperandReuser(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IBranchEntryCounter entries) :
    IMethodRewriteRule
{
    // The longest operand computation looked for: a field read through an address and a converted argument fit.
    internal const int OperandInstructionLimit = 8;

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs are keyed by instruction offset, which the rewrite renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null ||
            BranchCondition.CountForward(body) < 2)
        {
            return body;
        }
        var entryStacks = _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks;
        var indices = InstructionSpans.Indices(body);
        var entries = _entries.Count(body);
        var instructions = body.Instructions;
        var spans = new List<InstructionSpan>();
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        // Where the chains found already continue: the comparison there is part of its chain, not the start of another.
        // A later chain can share no other instruction with an earlier one: each continuation is reached from one
        // branch only, and a first computation holds no branch.
        var continued = new HashSet<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Match(body, indices, entries, entryStacks, index) is not { } chain || continued.Contains(chain.Start))
            {
                continue;
            }
            var first = locals.Count;
            foreach (var kind in chain.Kinds)
            {
                locals.Add(kind);
                localTypes.Add(CliTypeIdentity.FromStackKind(kind));
            }
            // The first computation stores its values, last first as the stack holds them, and loads them back.
            var last = instructions[index - 1];
            var stored = ImmutableArray.CreateBuilder<CilInstruction>();
            stored.Add(last);
            for (var value = chain.Kinds.Length - 1; value >= 0; value--)
            {
                stored.Add(InstructionSpans.Synthetic(last, CilOperation.StoreLocal, new CilOperand.Index(first + value)));
            }
            stored.AddRange(Loads(last, first, chain.Kinds.Length));
            spans.Add(new(index - 1, index - 1, stored.ToImmutable()));
            foreach (var start in chain.Continuations)
            {
                spans.Add(new(start, start + chain.Length - 1, Loads(instructions[start], first, chain.Kinds.Length)));
                continued.Add(start);
            }
        }
        if (spans.Count == 0)
        {
            return body;
        }
        spans.Sort(static (left, right) => left.First.CompareTo(right.First));
        return InstructionSpans.Splice(body with { Locals = locals.ToImmutable(), LocalSignatureTypes = localTypes.ToImmutable() },
            spans);
    }

    // A comparison chain from the conditional branch at index: the start of the instructions that compute its operands,
    // how many there are, their kinds, and where each later comparison's copy of them starts.
    private sealed record Chain(int Start, int Length, ImmutableArray<CliValueKind> Kinds, ImmutableArray<int> Continuations);

    private static Chain? Match(
        CilMethodBody body,
        Dictionary<int, int> indices,
        IReadOnlyDictionary<int, int> entries,
        StackDictionary entryStacks,
        int branchIndex)
    {
        var instructions = body.Instructions;
        if (Operands(instructions[branchIndex], entryStacks) is not { } kinds ||
            OperandStart(instructions, branchIndex, kinds.Length) is not { } start ||
            InstructionSpans.Entered(instructions, entries, start + 1, branchIndex + 1))
        {
            return null;
        }
        var length = branchIndex - start;
        var continuations = ImmutableArray.CreateBuilder<int>();
        for (var branch = branchIndex; Continuation(body, indices, entries, branch, start, length) is { } next;)
        {
            branch = next + length;
            if (Operands(instructions[branch], entryStacks) is not { } repeated || !repeated.SequenceEqual(kinds))
            {
                break;
            }
            continuations.Add(next);
        }
        return continuations.Count == 0 ? null : new(start, length, kinds, continuations.ToImmutable());
    }

    // The kinds of the values a forward conditional branch compares: numbers only, as Condition takes no other.
    private static ImmutableArray<CliValueKind>? Operands(
        CilInstruction branch,
        StackDictionary entryStacks) =>
        BranchCondition.IsForward(branch) &&
            entryStacks.TryGetValue(branch.Offset, out var entry) &&
            BranchCondition.Of(branch.Operation, entry) is { } condition
            ? entry[^condition.Operands..]
            : null;

    // Where the instructions start that compute the top `count` values before the instruction at end from nothing
    // below them, each without a side effect; null if no such run of at most OperandInstructionLimit does.
    private static int? OperandStart(ImmutableArray<CilInstruction> instructions, int end, int count)
    {
        var needed = count;
        for (var index = end - 1; index >= Math.Max(0, end - OperandInstructionLimit); index--)
        {
            if (Effect(instructions[index]) is not var (pops, pushes) || pushes > needed)
            {
                return null;
            }
            needed += pops - pushes;
            if (needed == 0)
            {
                return index;
            }
        }
        return null;
    }

    // Where the side of the branch at index that only the branch reaches starts, when it computes the same values
    // with the same instructions and branches on them next: its target, when the instructions before the target do not
    // fall into it, or the instruction after it, which no branch targets.
    private static int? Continuation(
        CilMethodBody body,
        Dictionary<int, int> indices,
        IReadOnlyDictionary<int, int> entries,
        int branchIndex,
        int start,
        int length)
    {
        var instructions = body.Instructions;
        var target = indices[((CilOperand.BranchTarget)instructions[branchIndex].Operand).Offset];
        if (target > branchIndex + 1 && EndsFlow(instructions[target - 1].Operation) &&
            entries.GetValueOrDefault(instructions[target].Offset) == 1 && Repeats(instructions, entries, start, target, length))
        {
            return target;
        }
        var after = branchIndex + 1;
        return after < instructions.Length && entries.GetValueOrDefault(instructions[after].Offset) == 0 &&
            Repeats(instructions, entries, start, after, length)
            ? after
            : null;
    }

    // Whether the instructions at copy repeat those at start, nothing enters them but at their first, and a branch
    // follows them.
    private static bool Repeats(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, int> entries,
        int start,
        int copy,
        int length)
    {
        if (copy + length >= instructions.Length || InstructionSpans.Entered(instructions, entries, copy + 1, copy + length + 1))
        {
            return false;
        }
        for (var offset = 0; offset < length; offset++)
        {
            if (instructions[start + offset].Operation != instructions[copy + offset].Operation ||
                instructions[start + offset].Operand != instructions[copy + offset].Operand)
            {
                return false;
            }
        }
        return true;
    }

    private static bool EndsFlow(CilOperation operation) =>
        operation is CilOperation.Return or CilOperation.Branch or CilOperation.Throw or CilOperation.Rethrow or
            CilOperation.Leave;

    // What an instruction that computes a value without a side effect pops and pushes (the shared table's numbers,
    // CilStackEffects); null for any other. It may read memory and may trap: the copy it stands for reads the same
    // memory after it, with nothing written between.
    private static (int Pops, int Pushes)? Effect(CilInstruction instruction) =>
        ComputesWithoutSideEffect(instruction.Operation) ? CilStackEffects.Of(instruction) : null;

    private static bool ComputesWithoutSideEffect(CilOperation operation) => operation is
        CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadLocalAddress or
        CilOperation.LoadArgumentAddress or CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or
        CilOperation.LoadFloat64 or
        CilOperation.LoadField or CilOperation.LoadObject or CilOperation.Negate or CilOperation.OnesComplement or
        CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
        CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
        CilOperation.ConvertFloat32 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or
        CilOperation.ConvertNumeric or
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.Divide or
        CilOperation.DivideUnsigned or CilOperation.Remainder or CilOperation.RemainderUnsigned or
        CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or
        CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned or CilOperation.CompareEqual or
        CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
        CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or CilOperation.LoadArrayElement;

    private static ImmutableArray<CilInstruction> Loads(CilInstruction source, int first, int count)
    {
        var loads = ImmutableArray.CreateBuilder<CilInstruction>(count);
        for (var value = 0; value < count; value++)
        {
            loads.Add(InstructionSpans.Synthetic(source, CilOperation.LoadLocal, new CilOperand.Index(first + value)));
        }
        return loads.MoveToImmutable();
    }
}
