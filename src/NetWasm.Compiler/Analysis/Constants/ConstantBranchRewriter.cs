// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A null reference is a constant too: the load an unwritten reference-typed static field folds to (see
// UnwrittenStaticFieldProgramReducer), a dup of it, and a load of a local it was stored to decide brtrue and brfalse
// and compare with another null. A null local's loads stay loads (an int32 local's become int32 constants), and a
// null feeds no arithmetic. A local or argument load is a constant too when every path into it stored the same one, as
// the flow across blocks finds (ConstantValueFlow): a specialized copy's constant argument, stored at its entry. So is a reference that is not null, a literal or a load of a local every path
// stored one to (a literal, a new object of a class, an array), and a dup of either: it decides brtrue and brfalse,
// as an inlined callee's null test of the literal a caller passed, and compares unequal to a null; nothing is known
// of two such references compared, or of one in arithmetic.
internal sealed class ConstantBranchRewriter(IControlFlowGraphBuilder graphs, IConstantValueFlow flow) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var graph = _graphs.Build(body);
        var facts = _flow.Solve(graph);
        var rewritten = body.Instructions.ToDictionary(instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var locals = new Dictionary<int, int>();
            var producers = new List<CilInstruction>();
            // The producers that push a null reference: a ldnull, a dup of one, or a load of a null local.
            var nulls = new HashSet<int>();
            // The producers that push a reference that is not null.
            var nonNulls = new HashSet<int>();
            var nullLocals = new HashSet<int>();
            // The dup that copied each null producer, and the producers already folded away: a dup still read after
            // the producer it copied goes pushes the null itself.
            var copies = new Dictionary<int, CilInstruction>();
            var removed = new HashSet<int>();
            void Remove(CilInstruction operand)
            {
                rewritten[operand.Offset] = operand with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                removed.Add(operand.Offset);
                if (copies.TryGetValue(operand.Offset, out var copy) && !removed.Contains(copy.Offset))
                {
                    // The dup followed its producer, so the producer read again pushes the same reference.
                    rewritten[copy.Offset] = nonNulls.Contains(operand.Offset)
                        ? copy with { Operation = operand.Operation, Operand = operand.Operand }
                        : copy with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() };
                }
            }

            foreach (var original in block.Instructions)
            {
                var instruction = original;
                if (instruction.Operation == CilOperation.Nop) continue;
                if (Int32Load(locals, facts, instruction) is { } constant)
                {
                    instruction = instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(constant) };
                    rewritten[instruction.Offset] = instruction;
                    changed = true;
                }

                if (instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 })
                {
                    producers.Add(instruction);
                    continue;
                }

                if ((instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index nullLocal } &&
                        nullLocals.Contains(nullLocal.Value)) ||
                    (instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument &&
                        facts.TryGetValue(instruction.Offset, out var known) && known.IsNull))
                {
                    producers.Add(instruction);
                    nulls.Add(instruction.Offset);
                    continue;
                }

                if (instruction.Operation == CilOperation.LoadNull)
                {
                    producers.Add(instruction);
                    nulls.Add(instruction.Offset);
                    continue;
                }

                if (instruction.Operation == CilOperation.LoadString ||
                    (instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument &&
                        facts.TryGetValue(instruction.Offset, out var reference) && reference.IsNonNull))
                {
                    producers.Add(instruction);
                    nonNulls.Add(instruction.Offset);
                    continue;
                }

                if (instruction.Operation == CilOperation.Duplicate && producers.Count > 0 &&
                    (nulls.Contains(producers[^1].Offset) || nonNulls.Contains(producers[^1].Offset)))
                {
                    copies[producers[^1].Offset] = instruction;
                    (nulls.Contains(producers[^1].Offset) ? nulls : nonNulls).Add(instruction.Offset);
                    producers.Add(instruction);
                    continue;
                }

                if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored })
                {
                    if (producers.Count > 0 && nulls.Contains(producers[^1].Offset))
                    {
                        producers.RemoveAt(producers.Count - 1);
                        locals.Remove(stored.Value);
                        nullLocals.Add(stored.Value);
                    }
                    else if (producers.Count > 0 && nonNulls.Contains(producers[^1].Offset))
                    {
                        producers.RemoveAt(producers.Count - 1);
                        locals.Remove(stored.Value);
                        nullLocals.Remove(stored.Value);
                    }
                    else if (producers.Count > 0)
                    {
                        locals[stored.Value] = ((CilOperand.ConstantI4)producers[^1].Operand).Value;
                        producers.RemoveAt(producers.Count - 1);
                        nullLocals.Remove(stored.Value);
                    }
                    else
                    {
                        locals.Remove(stored.Value);
                        nullLocals.Remove(stored.Value);
                    }
                    continue;
                }

                // A reference that is not null and a null: never equal, and the reference is above the null unsigned.
                if (producers.Count >= 2 &&
                    instruction.Operation is CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned or
                        CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual &&
                    ((nulls.Contains(producers[^2].Offset) && nonNulls.Contains(producers[^1].Offset)) ||
                        (nonNulls.Contains(producers[^2].Offset) && nulls.Contains(producers[^1].Offset))))
                {
                    var answer = instruction.Operation switch
                    {
                        CilOperation.CompareGreaterThanUnsigned => nonNulls.Contains(producers[^2].Offset) ? 1 : 0,
                        CilOperation.BranchIfNotEqual => 1,
                        _ => 0,
                    };
                    Remove(producers[^2]);
                    Remove(producers[^1]);
                    producers.RemoveRange(producers.Count - 2, 2);
                    changed = true;
                    if (instruction.Operand is CilOperand.BranchTarget)
                    {
                        rewritten[instruction.Offset] = instruction with
                        {
                            Operation = answer != 0 ? CilOperation.Branch : CilOperation.Nop,
                            Operand = answer != 0 ? instruction.Operand : new CilOperand.None(),
                        };
                        continue;
                    }
                    instruction = instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(answer) };
                    rewritten[instruction.Offset] = instruction;
                    producers.Add(instruction);
                    continue;
                }

                if (instruction.Operation == CilOperation.CompareEqual && producers.Count >= 2 &&
                    !nonNulls.Contains(producers[^1].Offset) && !nonNulls.Contains(producers[^2].Offset) &&
                    nulls.Contains(producers[^1].Offset) == nulls.Contains(producers[^2].Offset))
                {
                    var right = producers[^1];
                    var left = producers[^2];
                    Remove(left);
                    Remove(right);
                    var equal = Value(left, nulls) == Value(right, nulls);
                    instruction = instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(equal ? 1 : 0) };
                    rewritten[instruction.Offset] = instruction;
                    producers.RemoveRange(producers.Count - 2, 2);
                    producers.Add(instruction);
                    changed = true;
                    continue;
                }

                if (producers.Count >= 1 && !nulls.Contains(producers[^1].Offset) && !nonNulls.Contains(producers[^1].Offset) &&
                    instruction.Operation is CilOperation.Negate or CilOperation.OnesComplement)
                {
                    var operand = producers[^1];
                    var value = ((CilOperand.ConstantI4)operand.Operand).Value;
                    Remove(operand);
                    producers.RemoveAt(producers.Count - 1);
                    instruction = instruction with
                    {
                        Operation = CilOperation.LoadInt32,
                        Operand = new CilOperand.ConstantI4(instruction.Operation == CilOperation.Negate ? unchecked(-value) : ~value),
                    };
                    rewritten[instruction.Offset] = instruction;
                    producers.Add(instruction);
                    changed = true;
                    continue;
                }

                if (producers.Count >= 2 && !nonNulls.Contains(producers[^2].Offset) && !nonNulls.Contains(producers[^1].Offset) &&
                    (nulls.Contains(producers[^2].Offset), nulls.Contains(producers[^1].Offset)) is var (leftNull, rightNull) &&
                    (leftNull == rightNull) &&
                    (!leftNull || instruction.Operation is CilOperation.CompareGreaterThanUnsigned or
                        CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual) &&
                    Binary(instruction.Operation, Value(producers[^2], nulls), Value(producers[^1], nulls)) is { } result)
                {
                    foreach (var operand in (ReadOnlySpan<CilInstruction>)[producers[^2], producers[^1]])
                    {
                        Remove(operand);
                    }
                    producers.RemoveRange(producers.Count - 2, 2);
                    changed = true;
                    if (instruction.Operand is CilOperand.BranchTarget)
                    {
                        rewritten[instruction.Offset] = instruction with
                        {
                            Operation = result != 0 ? CilOperation.Branch : CilOperation.Nop,
                            Operand = result != 0 ? instruction.Operand : new CilOperand.None(),
                        };
                        // The branch is decided, and ends its block. The producers left pushed values still on the stack
                        // under its operands (a call's 0 argument): none is an operand of x <u 0 below.
                        continue;
                    }
                    instruction = instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(result) };
                    rewritten[instruction.Offset] = instruction;
                    producers.Add(instruction);
                    continue;
                }

                if (instruction.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse && producers.Count > 0)
                {
                    var condition = producers[^1];
                    var value = nonNulls.Contains(condition.Offset) || Value(condition, nulls) != 0;
                    var taken = value == (instruction.Operation == CilOperation.BranchIfTrue);
                    Remove(condition);
                    rewritten[instruction.Offset] = instruction with
                    {
                        Operation = taken ? CilOperation.Branch : CilOperation.Nop,
                        Operand = taken ? instruction.Operand : new CilOperand.None(),
                    };
                    changed = true;
                }

                // x <u 0 is never true and x >=u 0 always is, whatever x is (an inlined array enumerator's index against
                // the length of an empty array): the 0's push becomes the pop of x, and the branch goes or always jumps.
                if (instruction.Operation is CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned &&
                    producers.Count >= 1 && producers[^1] is var zero && !nulls.Contains(zero.Offset) &&
                    !nonNulls.Contains(zero.Offset) && Value(zero, nulls) == 0 &&
                    !copies.ContainsKey(zero.Offset))
                {
                    var taken = instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualUnsigned;
                    rewritten[zero.Offset] = zero with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
                    rewritten[instruction.Offset] = instruction with
                    {
                        Operation = taken ? CilOperation.Branch : CilOperation.Nop,
                        Operand = taken ? instruction.Operand : new CilOperand.None(),
                    };
                    changed = true;
                }

                // No inference through effects, aliases or unknown stack transformations.
                producers.Clear();
                nulls.Clear();
                nonNulls.Clear();
                locals.Clear();
                nullLocals.Clear();
            }
        }

        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }

    // The int32 a local or argument load reads: a local's stored earlier in this block, or one every path into the load
    // stored.
    private static int? Int32Load(Dictionary<int, int> locals, ConstantValueFacts facts, CilInstruction load) => load switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index local } when locals.TryGetValue(local.Value, out var value) => value,
        { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument } when
            facts.TryGetValue(load.Offset, out var known) && known.IsInt32 => known.Value,
        _ => null,
    };

    // A producer's value: its int32 constant, or 0 for a null reference.
    private static int Value(CilInstruction producer, HashSet<int> nulls) =>
        nulls.Contains(producer.Offset) ? 0 : ((CilOperand.ConstantI4)producer.Operand).Value;

    // The int32 result of a binary operation, comparison or two-operand branch
    // (1 when taken) on constants, wrapping as the instruction does; null when
    // the instruction is none of these or would throw.
    private static int? Binary(CilOperation operation, int left, int right) => operation switch
    {
        CilOperation.Add => unchecked(left + right),
        CilOperation.Subtract => unchecked(left - right),
        CilOperation.Multiply => unchecked(left * right),
        CilOperation.Divide when right != 0 && !(left == int.MinValue && right == -1) => left / right,
        CilOperation.Remainder when right != 0 && !(left == int.MinValue && right == -1) => left % right,
        CilOperation.DivideUnsigned when right != 0 => (int)((uint)left / (uint)right),
        CilOperation.RemainderUnsigned when right != 0 => (int)((uint)left % (uint)right),
        CilOperation.BitwiseAnd => left & right,
        CilOperation.BitwiseOr => left | right,
        CilOperation.BitwiseXor => left ^ right,
        // Wasm masks the count, as the emitted shift does.
        CilOperation.ShiftLeft => left << (right & 31),
        CilOperation.ShiftRightSigned => left >> (right & 31),
        CilOperation.ShiftRightUnsigned => (int)((uint)left >> (right & 31)),
        CilOperation.CompareGreaterThanSigned => left > right ? 1 : 0,
        CilOperation.CompareGreaterThanUnsigned => (uint)left > (uint)right ? 1 : 0,
        CilOperation.CompareLessThanSigned => left < right ? 1 : 0,
        CilOperation.CompareLessThanUnsigned => (uint)left < (uint)right ? 1 : 0,
        CilOperation.BranchIfEqual => left == right ? 1 : 0,
        CilOperation.BranchIfNotEqual => left != right ? 1 : 0,
        CilOperation.BranchIfGreaterThanSigned => left > right ? 1 : 0,
        CilOperation.BranchIfGreaterThanUnsigned => (uint)left > (uint)right ? 1 : 0,
        CilOperation.BranchIfGreaterThanOrEqualSigned => left >= right ? 1 : 0,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => (uint)left >= (uint)right ? 1 : 0,
        CilOperation.BranchIfLessThanSigned => left < right ? 1 : 0,
        CilOperation.BranchIfLessThanUnsigned => (uint)left < (uint)right ? 1 : 0,
        CilOperation.BranchIfLessThanOrEqualSigned => left <= right ? 1 : 0,
        CilOperation.BranchIfLessThanOrEqualUnsigned => (uint)left <= (uint)right ? 1 : 0,
        _ => null,
    };
}
