// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Analysis.Constants.NonNullBlocks;

internal sealed class NonNullBlockReader(
    ICalledMethodResolver calls,
    IStackEffectResolver effects,
    INonNullNeedsResolver needs,
    IBoxedStructReader boxes) : INonNullBlockReader
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly INonNullNeedsResolver _needs = needs ?? throw new ArgumentNullException(nameof(needs));
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));

    // A value: the methods it needs to be a reference that is not null, or null where it may be null; Identity follows
    // the copies dup, stloc and ldloc make within a block.
    private readonly record struct Value(ImmutableHashSet<string>? Needs, int Identity);

    public NonNullBlockOutcome Read(NonNullBody body, int block, NonNullBlockEntry entry)
    {
        var graph = body.Method.ControlFlow.Graph;
        // Every instruction of a block read here is one the stack validation reached.
        var stacks = body.Method.ControlFlow.InstructionEntryStacks;
        var instructions = graph.Blocks[block].Instructions;
        var stack = new List<Value>();
        // The locals and arguments the block reads or writes, with the values they hold as it goes.
        var touched = new Dictionary<int, Value>();
        var fieldStores = new List<NonNullFieldStore>();
        // Few blocks have one.
        List<int>? receivers = null;
        var (returns, returned) = (false, (ImmutableHashSet<string>?)null);
        var identities = 0;
        foreach (var needs in entry.Stack) stack.Add(new(needs, identities++));
        Value? tested = null;
        var successors = graph.Successors[block];
        for (var position = 0; position < instructions.Length; position++)
        {
            var instruction = instructions[position];
            var held = stacks[instruction.Offset];
            if (stack.Count != held.Length)
            {
                throw new InvalidOperationException(
                    $"{body.Method.Method.CanonicalName} holds {stack.Count} values at {instruction.Offset}, not the {held.Length} validated.");
            }
            var target = instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                ? _calls.Resolve(instruction)
                : null;
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                case CilOperation.CastClass:
                case CilOperation.Branch:
                    break;
                case CilOperation.LoadNull:
                    stack.Add(new(null, identities++));
                    break;
                case CilOperation.LoadArgument when body.Slots.NonNullArguments.Contains(((CilOperand.Index)instruction.Operand).Value):
                    stack.Add(new([], identities++));
                    break;
                case CilOperation.LoadString:
                    stack.Add(new([], identities++));
                    break;
                case CilOperation.Box when _boxes.Read(instruction) is not null:
                case CilOperation.NewArray:
                    stack[^1] = new([], identities++);
                    break;
                case CilOperation.NewObject when target is not null:
                    // The object a new delegate is made over, below the method's address.
                    if (target.Signature.ParameterTypes is [CliValueKind.ManagedReference, CliValueKind.NativeInt] &&
                        stack[^2].Needs is { IsEmpty: true }) (receivers ??= []).Add(instruction.Offset);
                    stack.RemoveRange(stack.Count - target.Signature.ParameterTypes.Length, target.Signature.ParameterTypes.Length);
                    stack.Add(new(target.DeclaringType.IsValueType ? null : [], identities++));
                    break;
                case CilOperation.Call or CilOperation.CallVirtual when target is not null:
                    var arguments = target.ArgumentCount;
                    if (instruction.Operation == CilOperation.CallVirtual && stack[^arguments].Needs is { IsEmpty: true })
                        (receivers ??= []).Add(instruction.Offset);
                    stack.RemoveRange(stack.Count - arguments, arguments);
                    if (target.Signature.ReturnType == CliValueKind.Void) break;
                    stack.Add(new(_needs.Resolve(body.Method.Method, instructions, position, target, body.Sites), identities++));
                    break;
                case CilOperation.LoadField or CilOperation.LoadStaticField when PushesReference(instructions, position):
                    if (instruction.Operation == CilOperation.LoadField) stack.RemoveAt(stack.Count - 1);
                    stack.Add(new(_needs.Resolve(CilOperands.FieldKey(instruction.Operand)), identities++));
                    break;
                case CilOperation.StoreField or CilOperation.StoreStaticField when held[^1] == CliValueKind.ManagedReference:
                    fieldStores.Add(new(CilOperands.FieldKey(instruction.Operand), instruction.Offset, stack[^1].Needs));
                    stack.RemoveRange(stack.Count - (instruction.Operation == CilOperation.StoreField ? 2 : 1),
                        instruction.Operation == CilOperation.StoreField ? 2 : 1);
                    break;
                case CilOperation.Duplicate:
                    stack.Add(stack[^1]);
                    break;
                case CilOperation.Pop:
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case CilOperation.StoreLocal or CilOperation.StoreArgument:
                    var stored = body.Variable(instruction);
                    if (!body.Slots.Unfollowed.Contains(stored)) touched[stored] = stack[^1];
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case CilOperation.LoadLocal or CilOperation.LoadArgument:
                    var local = body.Variable(instruction);
                    if (body.Slots.Unfollowed.Contains(local))
                    {
                        stack.Add(new(null, identities++));
                        break;
                    }
                    // One loaded keeps the value it gave, so a test of it says what it holds.
                    if (!touched.TryGetValue(local, out var loaded))
                    {
                        touched[local] = loaded = new(body.Values.Read(entry.Locals, local), identities++);
                    }
                    stack.Add(loaded);
                    break;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                    // Only a reference's test says it is not null.
                    tested = held[^1] == CliValueKind.ManagedReference ? stack[^1] : null;
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case CilOperation.Return:
                    returns = true;
                    returned = stack.Count != 0 ? stack[^1].Needs : null;
                    break;
                case CilOperation.GetObjectType:
                    if (stack[^1].Needs is { IsEmpty: true }) (receivers ??= []).Add(instruction.Offset);
                    stack[^1] = new([], identities++);
                    break;
                default:
                    // Any other instruction's values are not known. Where its stack effect is not known, it pops
                    // from the top and pushes at most one value, so the values below the next height less one
                    // keep what is known of them.
                    var height = position + 1 < instructions.Length
                        ? stacks[instructions[position + 1].Offset].Length
                        : successors.IsEmpty ? 0 : body.Height(graph.Blocks[successors[0]]);
                    var kept = Math.Min(height, (_effects.Resolve(instruction) ?? CilStackEffects.OfControlTransfer(instruction)) is { } effect
                        ? stack.Count - effect.Pops
                        : Math.Max(0, Math.Min(stack.Count, height - 1)));
                    stack.RemoveRange(kept, stack.Count - kept);
                    while (stack.Count < height) stack.Add(new(null, identities++));
                    break;
            }
        }
        var (taken, notTaken) = tested is null || successors.IsEmpty ? (-1, -1) : graph.GetConditionalTargets(block);
        var nonNull = taken == notTaken ? -1 : instructions[^1].Operation == CilOperation.BranchIfTrue ? taken : notTaken;
        var exit = successors.IsEmpty ? null : Exit(-1, entry.Locals);
        var testedExit = nonNull < 0 ? null : Exit(tested!.Value.Identity, entry.Locals);
        body.Values.EndBlock();
        return new(exit, testedExit, nonNull, returns, returned, fieldStores)
        {
            ProvenTest = tested is { Needs.IsEmpty: true },
            ProvenReceivers = receivers,
        };

        // Whether the instruction at the position pushes a reference, as the next instruction's entry stack says; a
        // load that ends its block is left to the instructions whose values are not known.
        bool PushesReference(ImmutableArray<CilInstruction> instructions, int position) => position + 1 < instructions.Length &&
            stacks[instructions[position + 1].Offset][^1] == CliValueKind.ManagedReference;

        // What the block leaves its successors: the value with the identity tested, on the edge where it is not null, is
        // a reference there, in the stack and in the locals that hold it.
        NonNullBlockEntry Exit(int identity, LocalValueTrie<ImmutableHashSet<string>?> state)
        {
            var locals = state;
            foreach (var (local, value) in touched)
            {
                locals = body.Values.Write(locals, local, value.Identity == identity ? [] : value.Needs);
            }
            var exit = new ImmutableHashSet<string>?[stack.Count];
            for (var index = 0; index < exit.Length; index++)
            {
                exit[index] = stack[index].Identity == identity ? [] : stack[index].Needs;
            }
            return new(exit, locals);
        }
    }
}
