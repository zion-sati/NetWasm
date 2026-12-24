// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseLoopPrefixEmitterTests
{
    private const int Test = 40;
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CilInstruction Written = I(CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly CilInstruction Read = I(CilOperation.LoadArgument, new CilOperand.Index(1));

    // Arrays the vector loop needs to be different objects are compared, and the loop itself runs when they are one.
    [Fact]
    public void ArraysThatWouldDependOnOneAnotherAreCompared()
    {
        var code = Emit(Loop([], []), [(Written, Read)]);

        var compare = code.FindIndex(static instruction => instruction.Operation == CilOperation.BranchIfEqual);
        Assert.Equal([Written.Operand, Read.Operand], code[(compare - 2)..compare].Select(static instruction => instruction.Operand));
        Assert.Equal(new CilOperand.BranchTarget(Test), code[compare].Operand);
        Assert.DoesNotContain(Emit(Loop([], []), []), static instruction => instruction.Operation == CilOperation.BranchIfEqual);
    }

    // The vector loop runs only while a vector of iterations is left, counted as a signed int. An index that wraps
    // round int passes both of its bounds tests, at the first iteration and the last, with most of those between
    // outside the array: the range it takes to wrap is no positive int, so the vector loop never starts.
    [Theory]
    [InlineData(int.MinValue, int.MaxValue, -2147483646, false)]
    [InlineData(int.MinValue, int.MaxValue, int.MinValue, false)]
    [InlineData(-1, int.MaxValue, 1, false)]
    [InlineData(0, 8, 0, true)]
    [InlineData(4, 8, 0, true)]
    [InlineData(5, 8, 0, false)]
    [InlineData(0, 9, 0, false)]
    [InlineData(-1, 8, 0, false)]
    [InlineData(-2, 6, 2, true)]
    [InlineData(8, 8, 0, false)]
    public void TheVectorLoopRunsOnlyWithinTheArray(int start, int end, int offset, bool vectors)
    {
        var loop = Loop([], []) with { Stores = [new Store(Written, offset, Int32, new Invariant([Read], CliValueKind.I4))] };

        Assert.Equal(vectors, ReachesTheVectorLoop(Emit(loop, []), start, end, length: 8));
    }

    // Runs the entry code for a counter, an end and arrays of the length; whether it stores a vector before it leaves.
    private static bool ReachesTheVectorLoop(List<CilInstruction> code, int start, int end, int length)
    {
        var locals = new Dictionary<int, int> { [0] = start, [1] = end };
        var stack = new Stack<int>();
        for (var index = 0; index < code.Count; index++)
        {
            var (operation, operand) = (code[index].Operation, code[index].Operand);
            bool taken;
            int right;
            switch (operation)
            {
                case CilOperation.LoadLocal: stack.Push(locals.GetValueOrDefault(((CilOperand.Index)operand).Value)); continue;
                case CilOperation.StoreLocal: locals[((CilOperand.Index)operand).Value] = stack.Pop(); continue;
                case CilOperation.LoadInt32: stack.Push(((CilOperand.ConstantI4)operand).Value); continue;
                case CilOperation.LoadArgument: stack.Push(1); continue;
                case CilOperation.LoadArrayLength: stack.Pop(); stack.Push(length); continue;
                case CilOperation.ConvertInt32: continue;
                case CilOperation.Add: right = stack.Pop(); stack.Push(unchecked(stack.Pop() + right)); continue;
                case CilOperation.Subtract: right = stack.Pop(); stack.Push(unchecked(stack.Pop() - right)); continue;
                // The broadcasts ahead of the vector loop; ConvertNativeUInt indexes its first store.
                case CilOperation.Call: continue;
                case CilOperation.ConvertNativeUInt: return true;
                case CilOperation.BranchIfFalse: taken = stack.Pop() == 0; break;
                case CilOperation.BranchIfGreaterThanOrEqualSigned: right = stack.Pop(); taken = stack.Pop() >= right; break;
                case CilOperation.BranchIfGreaterThanOrEqualUnsigned: right = stack.Pop(); taken = (uint)stack.Pop() >= (uint)right; break;
                case CilOperation.BranchIfLessThanSigned: right = stack.Pop(); taken = stack.Pop() < right; break;
                case CilOperation.BranchIfLessThanUnsigned: right = stack.Pop(); taken = (uint)stack.Pop() < (uint)right; break;
                default: throw new InvalidOperationException(operation.ToString());
            }
            if (taken) return false;
        }
        return false;
    }

    // After the vector loop, a copied element and a copy of the counter hold the last iteration's values.
    [Fact]
    public void CopiesHoldTheLastIterationsValues()
    {
        var code = Emit(Loop(new() { [2] = new Linear(1, 5) }, new() { [3] = new Element(Read, 0, Int32) }), []);

        var element = code.FindIndex(static instruction => instruction.Operation == CilOperation.LoadArrayElement);
        Assert.Equal(new CilOperand.TypeIdentity(Int32), code[element].Operand);
        Assert.Equal((CilOperation.StoreLocal, new CilOperand.Index(3)), (code[element + 1].Operation, code[element + 1].Operand));
        var alias = code.FindIndex(static instruction =>
            instruction.Operation == CilOperation.StoreLocal && instruction.Operand is CilOperand.Index { Value: 2 });
        Assert.Equal(
            [
                (CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
                (CilOperation.Add, new CilOperand.None()), (CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
                (CilOperation.Add, new CilOperand.None()),
            ],
            code[(alias - 5)..alias].Select(static instruction => (instruction.Operation, instruction.Operand)));
    }

    private static ElementwiseLoop Loop(Dictionary<int, Linear> aliases, Dictionary<int, Element> copies) =>
        new(0, [I(CilOperation.LoadLocal, new CilOperand.Index(1))],
            [new Store(Written, 0, Int32, new Element(Read, 0, Int32))], [], aliases, copies, CliValueKind.I4, []);

    private static List<CilInstruction> Emit(ElementwiseLoop loop, List<(CilInstruction, CilInstruction)> hazards)
    {
        var kinds = ImmutableArray.CreateBuilder<CliValueKind>();
        kinds.AddRange(Enumerable.Repeat(CliValueKind.I4, 4));
        var types = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        types.AddRange(Enumerable.Repeat(Int32, 4));
        return new ElementwiseLoopPrefixEmitter(new Methods(), new Hazards(hazards)).Emit(Test, loop, kinds, types, out _);
    }

    private static CilInstruction I(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    private sealed class Hazards(List<(CilInstruction, CilInstruction)> pairs) : IElementwiseHazardFinder
    {
        public List<(CilInstruction, CilInstruction)>? Find(List<Store> stores, IEnumerable<Fold> folds, IEnumerable<Element> copies) =>
            pairs;
    }

    private sealed class Methods : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            var signature = MethodSignatureModel.Create(lane);
            return new(new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Vector", true, signature, 0),
                CliTypeIdentity.Named(Assembly, "", "Vectors", isValueType: false), [], signature);
        }
    }
}
