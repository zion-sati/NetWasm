// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FinalValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FinalValues;

// Loops over ints for the final value actors' tests: int Run(int, int) with four int locals, of which local 0 is the
// counter and local 1 a sum.
internal static class SummingLoops
{
    // counter = start; while (counter test bound) { body; counter += step; } after, which returns.
    public static CilMethodBody Counted(Action<CilBuilder> start, int step, Action<CilBuilder> bound, CilOperation test,
        Action<CilBuilder> body, Action<CilBuilder> after)
    {
        var code = new CilBuilder();
        start(code);
        code.Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "test").Label("start");
        body(code);
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, step).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("test").Local(CilOperation.LoadLocal, 0);
        bound(code);
        code.Branch(test, "start");
        after(code);
        return LoopFixture.Body(code.Return());
    }

    // for (counter = 0; counter < argument 0; counter++) body; then after, which returns.
    public static CilMethodBody Rising(Action<CilBuilder> body, Action<CilBuilder> after) =>
        Counted(code => Constant(code, 0), 1, code => code.Local(CilOperation.LoadArgument, 0), CilOperation.BranchIfLessThanSigned, body, after);

    public static void Constant(CilBuilder code, int value) => code.Op(CilOperation.LoadInt32, value);

    // sum += counter, where the sum is a local.
    public static void Sum(CilBuilder code) => Sum(code, 1);

    public static void Sum(CilBuilder code, int local) => code.Local(CilOperation.LoadLocal, local).Local(CilOperation.LoadLocal, 0)
        .Op(CilOperation.Add).Local(CilOperation.StoreLocal, local);

    public static void Load(CilBuilder code, int local) => code.Local(CilOperation.LoadLocal, local);

    public static bool Loops(CilMethodBody body) => body.Instructions.Any(static instruction =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target <= instruction.Offset);

    // What the method returns, run as IL runs it.
    public static int Run(CilMethodBody body, int first, int second)
    {
        int[] arguments = [first, second];
        var locals = new int[body.Locals.Length];
        var stack = new Stack<long>();
        var at = 0;
        int Pop() => unchecked((int)stack.Pop());
        void Push(int value) => stack.Push(value);
        var wide = false;
        var positions = body.Instructions.Select(static (item, position) => (item.Offset, position)).ToDictionary();
        while (true)
        {
            var instruction = body.Instructions[at++];
            var index = (instruction.Operand as CilOperand.Index)?.Value ?? 0;
            void Jump(bool taken)
            {
                if (taken) at = positions[((CilOperand.BranchTarget)instruction.Operand).Offset];
            }
            void Compared(Func<int, int, bool> compare, Action<bool> then)
            {
                var right = Pop();
                then(compare(Pop(), right));
            }
            void Computed(Func<int, int, int> compute)
            {
                var right = Pop();
                Push(unchecked(compute(Pop(), right)));
            }
            switch (instruction.Operation)
            {
                case CilOperation.Return: return Pop();
                case CilOperation.Nop: break;
                case CilOperation.LoadInt32: Push(((CilOperand.ConstantI4)instruction.Operand).Value); break;
                case CilOperation.LoadLocal: Push(locals[index]); break;
                case CilOperation.StoreLocal: locals[index] = Pop(); break;
                case CilOperation.LoadArgument: Push(arguments[index]); break;
                case CilOperation.StoreArgument: arguments[index] = Pop(); break;
                case CilOperation.Duplicate: stack.Push(stack.Peek()); break;
                case CilOperation.Pop: stack.Pop(); break;
                case CilOperation.Negate: Push(unchecked(-Pop())); break;
                case CilOperation.Add: Computed((left, right) => left + right); break;
                case CilOperation.Subtract: Computed((left, right) => left - right); break;
                case CilOperation.ShiftLeft: Computed((left, right) => left << right); break;
                // Only the writer's one product is 64 bits wide: it follows its operands' widening.
                case CilOperation.ConvertInt64Unsigned: stack.Push((uint)Pop()); wide = true; break;
                case CilOperation.Multiply when wide: stack.Push(unchecked(stack.Pop() * stack.Pop())); wide = false; break;
                case CilOperation.Multiply: Computed((left, right) => left * right); break;
                case CilOperation.ShiftRightUnsigned:
                    var count = Pop();
                    stack.Push(stack.Pop() >>> count);
                    break;
                case CilOperation.ConvertInt32: Push(Pop()); break;
                case CilOperation.Select:
                    var condition = Pop();
                    var otherwise = Pop();
                    var chosen = Pop();
                    Push(condition != 0 ? chosen : otherwise);
                    break;
                case CilOperation.CompareLessThanSigned: Compared((left, right) => left < right, taken => Push(taken ? 1 : 0)); break;
                case CilOperation.CompareLessThanUnsigned: Compared((left, right) => (uint)left < (uint)right, taken => Push(taken ? 1 : 0)); break;
                case CilOperation.CompareGreaterThanSigned: Compared((left, right) => left > right, taken => Push(taken ? 1 : 0)); break;
                case CilOperation.CompareGreaterThanUnsigned: Compared((left, right) => (uint)left > (uint)right, taken => Push(taken ? 1 : 0)); break;
                case CilOperation.Branch: Jump(true); break;
                case CilOperation.BranchIfTrue: Jump(Pop() != 0); break;
                case CilOperation.BranchIfNotEqual: Compared((left, right) => left != right, Jump); break;
                case CilOperation.BranchIfLessThanSigned: Compared((left, right) => left < right, Jump); break;
                case CilOperation.BranchIfLessThanUnsigned: Compared((left, right) => (uint)left < (uint)right, Jump); break;
                case CilOperation.BranchIfGreaterThanSigned: Compared((left, right) => left > right, Jump); break;
                case CilOperation.BranchIfGreaterThanUnsigned: Compared((left, right) => (uint)left > (uint)right, Jump); break;
                default: throw new NotSupportedException($"{instruction.Operation}");
            }
        }
    }
}
