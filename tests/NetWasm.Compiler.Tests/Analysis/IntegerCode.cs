// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// Straight-line code with named labels, a static method of three int32 arguments returning an int32, and an
// interpreter for the integer subset such bodies use.
internal sealed class IntegerCode
{
    private static readonly AssemblyIdentity Fixture = new("fixture");

    private readonly List<(CilOperation Operation, object? Operand)> _lines = [];
    private readonly Dictionary<string, int> _labels = [];

    public int this[string label] => _labels[label];

    public IntegerCode Label(string name)
    {
        _labels.Add(name, _lines.Count);
        return this;
    }

    public IntegerCode Op(CilOperation operation) => Add(operation, null);

    // An operation on a local or an argument: starg, ldloca, ldarga.
    public IntegerCode Op(CilOperation operation, int index) => Add(operation, new CilOperand.Index(index));

    // An operation with any other operand: a type, a method, a field or a conversion.
    public IntegerCode Op(CilOperation operation, CilOperand operand) => Add(operation, operand);

    public IntegerCode Arg(int index) => Add(CilOperation.LoadArgument, new CilOperand.Index(index));

    public IntegerCode Load(int index) => Add(CilOperation.LoadLocal, new CilOperand.Index(index));

    public IntegerCode Store(int index) => Add(CilOperation.StoreLocal, new CilOperand.Index(index));

    public IntegerCode Ld(int value) => Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public IntegerCode Ld8(long value) => Add(CilOperation.LoadInt64, new CilOperand.ConstantI8(value));

    public IntegerCode Go(CilOperation operation, string label) => Add(operation, label);

    // `v <op> compared` for a two-value branch, `v` itself for brtrue and brfalse.
    public IntegerCode Test(CilOperation branch, int compared, string label) =>
        (branch is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ? this : Ld(compared)).Go(branch, label);

    public CilMethodBody Body(
        ImmutableArray<CliValueKind> locals = default,
        Func<IntegerCode, CilExceptionRegion[]>? regions = null) =>
        new(new MethodDefinitionModel(new(Fixture, 0x06000001), new(Fixture, 0x02000002), "Run", true,
                new MethodSignatureModel(CliValueKind.I4, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]), 1),
            8, locals.IsDefault ? [] : locals,
            [.. _lines.Select((line, index) => new CilInstruction(index, index + 1, line.Operation, line.Operand switch
            {
                string label => new CilOperand.BranchTarget(_labels[label]),
                CilOperand operand => operand,
                _ => new CilOperand.None(),
            }))])
        {
            ExceptionRegions = regions is null ? [] : [.. regions(this)],
        };

    private IntegerCode Add(CilOperation operation, object? operand)
    {
        _lines.Add((operation, operand));
        return this;
    }

    public int Count => _lines.Count;

    // Runs the integer subset these bodies use. A division by zero throws, as does a checked sum that does not fit, and a catch gets the exception as 1. A run that ends
    // with an exception nothing catches gives what local 0 holds then, as a number no return gives.
    public static int Run(CilMethodBody body, int a, int b, int c) => Run(body, a, b, c, []);

    // The first locals start with the values given. A reference is a number too, and null is 0.
    public static int Run(CilMethodBody body, int a, int b, int c, int[] held)
    {
        int[] arguments = [a, b, c];
        var locals = new int[body.Locals.Length];
        held.CopyTo(locals, 0);
        var indices = body.Instructions.Select(static (instruction, index) => (instruction.Offset, index))
            .ToDictionary(static pair => pair.Offset, static pair => pair.index);
        var stack = new Stack<int>();
        var handlers = new HandlerRun(body);
        var position = 0;
        for (var executed = 0; executed < 10_000; executed++)
        {
            var instruction = body.Instructions[position++];
            var target = instruction.Operand is CilOperand.BranchTarget branch ? indices[branch.Offset] : -1;
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    break;
                case CilOperation.LoadArgument:
                    stack.Push(arguments[((CilOperand.Index)instruction.Operand).Value]);
                    break;
                case CilOperation.LoadLocal:
                    stack.Push(locals[((CilOperand.Index)instruction.Operand).Value]);
                    break;
                case CilOperation.StoreLocal:
                    locals[((CilOperand.Index)instruction.Operand).Value] = stack.Pop();
                    break;
                case CilOperation.StoreArgument:
                    arguments[((CilOperand.Index)instruction.Operand).Value] = stack.Pop();
                    break;
                case CilOperation.LoadInt32:
                    stack.Push(((CilOperand.ConstantI4)instruction.Operand).Value);
                    break;
                case CilOperation.LoadNull:
                    stack.Push(0);
                    break;
                case CilOperation.Pop:
                    stack.Pop();
                    break;
                case CilOperation.Duplicate:
                    stack.Push(stack.Peek());
                    break;
                case CilOperation.Select:
                    var condition = stack.Pop();
                    var whenFalse = stack.Pop();
                    var whenTrue = stack.Pop();
                    stack.Push(condition != 0 ? whenTrue : whenFalse);
                    break;
                case CilOperation.Branch:
                    position = target;
                    break;
                case CilOperation.Leave:
                    position = indices[handlers.Leave(instruction.Offset, ((CilOperand.BranchTarget)instruction.Operand).Offset)!.Value];
                    stack.Clear();
                    break;
                case CilOperation.EndFinally:
                    if (handlers.EndHandler() is not { } onward) return Uncaught(locals[0]);
                    position = indices[onward];
                    stack = Entered(body, onward);
                    break;
                case CilOperation.Divide when stack.Peek() == 0:
                case CilOperation.AddChecked or CilOperation.SubtractChecked when Overflows(instruction.Operation, stack):
                    if (handlers.Throw(instruction.Offset) is not { } handler) return Uncaught(locals[0]);
                    position = indices[handler];
                    stack = Entered(body, handler);
                    break;
                case CilOperation.BranchIfTrue:
                    position = stack.Pop() != 0 ? target : position;
                    break;
                case CilOperation.BranchIfFalse:
                    position = stack.Pop() == 0 ? target : position;
                    break;
                case CilOperation.Return:
                    return stack.Pop();
                default:
                    var right = stack.Pop();
                    var left = stack.Pop();
                    var (value, branches) = Binary(instruction.Operation, left, right);
                    if (branches)
                    {
                        position = value != 0 ? target : position;
                    }
                    else
                    {
                        stack.Push(value);
                    }
                    break;
            }
        }
        throw new InvalidOperationException("The body did not return.");
    }

    private static int Uncaught(int held) => 1_000_000 + held;

    private static Stack<int> Entered(CilMethodBody body, int offset) => new(body.ExceptionRegions.Any(region =>
        region.Kind == CilExceptionRegionKind.Catch && region.HandlerOffset == offset) ? [1] : Array.Empty<int>());

    private static bool Overflows(CilOperation operation, Stack<int> stack)
    {
        long right = stack.Peek(), left = stack.ElementAt(1);
        var sum = operation == CilOperation.AddChecked ? left + right : left - right;
        return sum != (int)sum;
    }

    private static (int Value, bool Branches) Binary(CilOperation operation, int left, int right) => operation switch
    {
        CilOperation.Add or CilOperation.AddChecked => (unchecked(left + right), false),
        CilOperation.Subtract or CilOperation.SubtractChecked => (unchecked(left - right), false),
        CilOperation.Divide => (left / right, false),
        CilOperation.BitwiseAnd => (left & right, false),
        CilOperation.BitwiseOr => (left | right, false),
        CilOperation.CompareEqual => (left == right ? 1 : 0, false),
        CilOperation.CompareGreaterThanSigned => (left > right ? 1 : 0, false),
        CilOperation.CompareGreaterThanUnsigned => ((uint)left > (uint)right ? 1 : 0, false),
        CilOperation.CompareLessThanSigned => (left < right ? 1 : 0, false),
        CilOperation.CompareLessThanUnsigned => ((uint)left < (uint)right ? 1 : 0, false),
        CilOperation.BranchIfEqual => (left == right ? 1 : 0, true),
        CilOperation.BranchIfNotEqual => (left != right ? 1 : 0, true),
        CilOperation.BranchIfGreaterThanSigned => (left > right ? 1 : 0, true),
        CilOperation.BranchIfGreaterThanOrEqualSigned => (left >= right ? 1 : 0, true),
        CilOperation.BranchIfLessThanSigned => (left < right ? 1 : 0, true),
        CilOperation.BranchIfLessThanOrEqualSigned => (left <= right ? 1 : 0, true),
        CilOperation.BranchIfGreaterThanUnsigned => ((uint)left > (uint)right ? 1 : 0, true),
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => ((uint)left >= (uint)right ? 1 : 0, true),
        CilOperation.BranchIfLessThanUnsigned => ((uint)left < (uint)right ? 1 : 0, true),
        CilOperation.BranchIfLessThanOrEqualUnsigned => ((uint)left <= (uint)right ? 1 : 0, true),
        _ => throw new NotSupportedException(operation.ToString()),
    };

    public static void Validate(CilMethodBody body)
    {
        var program = new EmptyProgram();
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    internal sealed class EmptyProgram : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
