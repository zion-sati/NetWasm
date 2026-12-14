// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The comparisons `t == typeof(X)` a body makes, in the one shape the specializer gives Type equality (a ceq, the ceq
// a != negates, a pure reference comparison call, or a beq or bne.un), with typeof(X) pushed last
// (`...t; ldtoken X; MaterializeType; ceq`) or first with t a local or argument read after it
// (`ldtoken X; MaterializeType; ldarg t; ceq`). No instruction after the first it rewrites may be a branch target or an
// exception region boundary, so the instructions run only in order.
internal sealed class TypeComparisonSiteFinder(
    ICalledMethodResolver calledMethods,
    IPureReferenceComparisonClassifier comparisons) : ITypeComparisonSiteFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IPureReferenceComparisonClassifier _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public ImmutableArray<TypeComparisonSite> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        List<int>? operations = null;
        HashSet<int>? entries = null;
        var sites = ImmutableArray.CreateBuilder<TypeComparisonSite>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation != CilOperation.MaterializeType) continue;
            operations ??= Operations(instructions);
            entries ??= Entries(body);
            if (Site(instructions, operations, operations.BinarySearch(index), entries) is { } site) sites.Add(site);
        }
        return sites.ToImmutable();
    }

    private TypeComparisonSite? Site(ImmutableArray<CilInstruction> instructions, List<int> operations, int materialize,
        HashSet<int> entries)
    {
        if (materialize == 0 || materialize + 1 >= operations.Count ||
            instructions[operations[materialize - 1]] is not
            { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var type } } ||
            !IsCandidate(type))
        {
            return null;
        }
        var first = materialize - 1;
        // typeof(X) pushed last: the comparison follows it, and the value it compares is below.
        if (Answer(instructions, operations, materialize + 1) is { } pushedLast)
        {
            var rewritten = new List<(int Index, CilInstruction Instruction)>
            {
                (operations[first], Replaced(instructions[operations[first]], CilOperation.Pop)),
            };
            for (var gone = first + 1; gone <= materialize; gone++)
                rewritten.Add((operations[gone], Replaced(instructions[operations[gone]], CilOperation.Nop)));
            rewritten.AddRange(pushedLast.Rewritten);
            return Interrupted(instructions, rewritten, entries)
                ? null
                : Site(type, rewritten, operations, first, materialize, pushedLast, instructions, entries);
        }
        // typeof(X) pushed first: a local or argument is read after it, then compared.
        var load = materialize + 1;
        if (!ReadsLocalOrArgument(instructions[operations[load]]) || load + 1 >= operations.Count ||
            Answer(instructions, operations, load + 1) is not { } pushedFirst)
        {
            return null;
        }
        var removed = new List<(int Index, CilInstruction Instruction)>();
        for (var gone = first; gone <= load; gone++)
            removed.Add((operations[gone], Replaced(instructions[operations[gone]], CilOperation.Nop)));
        removed.AddRange(pushedFirst.Rewritten);
        return Interrupted(instructions, removed, entries)
            ? null
            : Site(type, removed, operations, first, materialize, pushedFirst, instructions, entries);
    }

    // The comparison's rewrite once it answers false, and what it leaves on the stack: whether the value is true when the
    // types are equal, or, for a beq or bne.un, whether the branch it is is taken then.
    private sealed record Comparison(List<(int Index, CilInstruction Instruction)> Rewritten, bool TrueWhenEqual,
        bool Branches);

    // What the comparison at the operation becomes once it answers false, with the `ldc.i4.0; ceq` that negates a ceq for
    // !=: null when it is not a comparison of two references.
    private Comparison? Answer(ImmutableArray<CilInstruction> instructions, List<int> operations, int position)
    {
        var comparison = instructions[operations[position]];
        switch (comparison.Operation)
        {
            case CilOperation.BranchIfEqual:
                return new([(operations[position], Replaced(comparison, CilOperation.Nop))], true, true);
            case CilOperation.BranchIfNotEqual:
                return new([(operations[position], comparison with { Operation = CilOperation.Branch })], false, true);
            case CilOperation.Call when _calledMethods.Resolve(comparison) is { } method && _comparisons.Classify(method) is { } kind:
                return new([(operations[position], Constant(comparison, kind == ReferenceComparison.NotEqual))],
                    kind == ReferenceComparison.Equal, false);
            case CilOperation.CompareEqual:
                if (position + 2 < operations.Count &&
                    instructions[operations[position + 1]] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } } zero &&
                    instructions[operations[position + 2]] is { Operation: CilOperation.CompareEqual } negation)
                {
                    return new(
                    [
                        (operations[position], Replaced(comparison, CilOperation.Nop)),
                        (operations[position + 1], Replaced(zero, CilOperation.Nop)),
                        (operations[position + 2], Constant(negation, true)),
                    ], false, false);
                }
                return new([(operations[position], Constant(comparison, false))], true, false);
            default:
                return null;
        }
    }

    private static TypeComparisonSite Site(CliTypeIdentity type, List<(int Index, CilInstruction Instruction)> rewritten,
        List<int> operations, int first, int materialize, Comparison comparison, ImmutableArray<CilInstruction> instructions,
        HashSet<int> entries)
    {
        var site = new TypeComparisonSite(type, [.. rewritten.ConvertAll(item => item.Index)],
            [.. rewritten.ConvertAll(item => item.Instruction)])
        {
            Token = operations[first],
            Materialize = operations[materialize],
        };
        var last = rewritten[^1].Index;
        if (comparison.Branches) return site with { Branch = last, TakenWhenEqual = comparison.TrueWhenEqual };
        // The answer is tested by the next instruction that does something, which control reaches only from it.
        var next = operations.BinarySearch(last) + 1;
        if (next >= operations.Count ||
            instructions[operations[next]].Operation is not (CilOperation.BranchIfTrue or CilOperation.BranchIfFalse))
        {
            return site;
        }
        for (var index = last + 1; index <= operations[next]; index++)
        {
            if (entries.Contains(instructions[index].Offset)) return site;
        }
        return site with
        {
            Branch = operations[next],
            TakenWhenEqual = (instructions[operations[next]].Operation == CilOperation.BranchIfTrue) == comparison.TrueWhenEqual,
        };
    }

    // Whether control can arrive part way through the rewritten instructions other than in order.
    private static bool Interrupted(ImmutableArray<CilInstruction> instructions,
        List<(int Index, CilInstruction Instruction)> rewritten, HashSet<int> entries)
    {
        for (var position = rewritten[0].Index + 1; position <= rewritten[^1].Index; position++)
        {
            if (entries.Contains(instructions[position].Offset)) return true;
        }
        return false;
    }

    // A class, struct or closed generic instantiation, not a generic definition. Arrays, pointers and by-references are
    // made from their element at run time (a shared array's GetType, MakeArrayType), and primitives always exist.
    private static bool IsCandidate(CliTypeIdentity type) =>
        !type.ContainsGenericParameters &&
        (type.Shape == CliTypeShape.GenericInstantiation ||
         type.Shape == CliTypeShape.Named && type.FullName is { } name && !name.Contains('`', StringComparison.Ordinal));

    private static bool ReadsLocalOrArgument(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadArgument or CilOperation.LoadLocal;

    private static CilInstruction Replaced(CilInstruction instruction, CilOperation operation) =>
        instruction with { Operation = operation, Operand = new CilOperand.None() };

    private static CilInstruction Constant(CilInstruction instruction, bool value) =>
        instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(value ? 1 : 0) };

    // The indexes of the instructions that do something, in order.
    private static List<int> Operations(ImmutableArray<CilInstruction> instructions)
    {
        var operations = new List<int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation != CilOperation.Nop) operations.Add(index);
        }
        return operations;
    }

    // Every offset control can arrive at other than by falling through: branch targets (a body holds no switch, which
    // decoding lowers), and the starts and ends of exception regions.
    private static HashSet<int> Entries(CilMethodBody body)
    {
        var entries = CilBranchTargets.Of(body.Instructions);
        foreach (var region in body.ExceptionRegions)
        {
            entries.Add(region.TryOffset);
            entries.Add(region.TryOffset + region.TryLength);
            entries.Add(region.HandlerOffset);
            entries.Add(region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is { } filter) entries.Add(filter);
        }
        return entries;
    }
}
