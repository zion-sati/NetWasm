// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// Runs the method: the number decides each branch it comes to. Anything else that could be seen, throw or run for ever
// ends the walk, as does a test of a value the number does not give.
internal sealed class IdleCleanupDecider(
    IExactArgumentBodyReader bodies, IAccessedFieldReader fields, IStateOperationEvaluator operations) : IIdleCleanupDecider
{
    private readonly IExactArgumentBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IStateOperationEvaluator _operations = operations ?? throw new ArgumentNullException(nameof(operations));

    public bool IsIdle(MethodInstanceModel method, CliTypeIdentity type, FieldNumber state)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(type);
        if (_bodies.Read(method, 0, type) is not { } body) return false;
        var indices = InstructionSpans.Indices(body);
        var run = new Run(state.Value);
        var index = 0;
        while (true)
        {
            var instruction = body.Instructions[index];
            if (instruction.Operation == CilOperation.Return) return true;
            if (Step(run, instruction, state.Field) is not { } goes) return false;
            index++;
            if (!goes) continue;
            var target = ((CilOperand.BranchTarget)instruction.Operand).Offset;
            if (target <= instruction.Offset || instruction.Operation == CilOperation.Leave && RunsFinally(body, instruction.Offset, target)) return false;
            index = indices[target];
        }
    }

    // Whether the instruction goes to its target, or null for one that ends the walk.
    private bool? Step(Run run, CilInstruction instruction, EntityKey state)
    {
        var stack = run.Stack;
        switch (instruction.Operation)
        {
            case CilOperation.Nop:
                return false;
            case CilOperation.Branch:
            case CilOperation.Leave:
                return true;
            case CilOperation.LoadArgument:
                stack.Push(Value.Object);
                return false;
            case CilOperation.LoadInt32:
                stack.Push(Value.Of(((CilOperand.ConstantI4)instruction.Operand).Value));
                return false;
            case CilOperation.LoadNull:
                stack.Push(Value.Unknown);
                return false;
            case CilOperation.LoadLocal:
                stack.Push(run.Locals.GetValueOrDefault(((CilOperand.Index)instruction.Operand).Value, Value.Unknown));
                return false;
            case CilOperation.StoreLocal:
                run.Locals[((CilOperand.Index)instruction.Operand).Value] = stack.Pop();
                return false;
            case CilOperation.LoadField:
                if (stack.Pop() != Value.Object) return null;
                stack.Push(_fields.Read(instruction).Field == state ? run.State : Value.Unknown);
                return false;
            case CilOperation.LoadFieldAddress:
                if (stack.Pop() != Value.Object || _fields.Read(instruction).Field == state) return null;
                stack.Push(Value.Address);
                return false;
            case CilOperation.InitializeObject:
                return stack.Pop() == Value.Address ? false : null;
            case CilOperation.StoreField:
                var stored = stack.Pop();
                if (stack.Pop() != Value.Object) return null;
                if (_fields.Read(instruction).Field == state) run.State = stored;
                return false;
            case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                return stack.Pop().Number is { } tested ? tested != 0 == (instruction.Operation == CilOperation.BranchIfTrue) : null;
            default:
                return Computed(stack, instruction);
        }
    }

    private bool? Computed(Stack<Value> stack, CilInstruction instruction)
    {
        if (stack.Count < 2 || stack.Pop().Number is not { } right || stack.Pop().Number is not { } left ||
            _operations.Evaluate(instruction.Operation, left, right) is not { } result)
        {
            return null;
        }
        if (instruction.Operand is CilOperand.BranchTarget) return result != 0;
        stack.Push(Value.Of(result));
        return false;
    }

    private static bool RunsFinally(CilMethodBody body, int source, int target) => body.ExceptionRegions.Any(region =>
        region.Kind == CilExceptionRegionKind.Finally && region.Protects(source) && !region.Protects(target));

    private sealed class Run(int state)
    {
        public Value State { get; set; } = Value.Of(state);

        public Stack<Value> Stack { get; } = [];

        public Dictionary<int, Value> Locals { get; } = [];
    }

    private enum ValueKind
    {
        Unknown,
        // The object the method runs on.
        Object,
        // The address of one of its fields.
        Address,
        Number,
    }

    private readonly record struct Value(ValueKind Kind, int? Number)
    {
        public static Value Unknown { get; }

        public static Value Object { get; } = new(ValueKind.Object, null);

        public static Value Address { get; } = new(ValueKind.Address, null);

        public static Value Of(int number) => new(ValueKind.Number, number);
    }
}
