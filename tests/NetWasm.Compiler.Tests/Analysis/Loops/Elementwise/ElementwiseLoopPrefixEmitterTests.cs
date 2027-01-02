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

    // The hazards found are tested ahead of the vector loop, and the loop itself runs when one holds.
    [Fact]
    public void HazardsAreTestedAheadOfTheVectorLoop()
    {
        var hazard = new SameArrayHazard(Written, Read);
        var tests = new HazardTests();

        var code = Emit(Loop([], []), [hazard], tests);

        Assert.Equal((hazard, new CilOperand.BranchTarget(Test)), Assert.Single(tests.Tested));
        Assert.True(code.FindIndex(static instruction => instruction.Operation == CilOperation.Nop) <
            code.FindLastIndex(static instruction => instruction.Operation == CilOperation.Branch));
    }

    // A store through a span takes the span's reference and its index as the body extended it, and is checked for
    // address 0 with the span's other accesses, from the lowest to the highest.
    [Fact]
    public void AStoreThroughASpanTakesItsReferenceAndIndex()
    {
        var add = I(CilOperation.Call, new CilOperand.None());
        var indexer = new SpanIndexer(add, I(CilOperation.ConvertNativeUInt, new CilOperand.None()));
        var loop = Loop([], []) with
        {
            Stores = [new Store(Written, 2, Int32, new Element(Written, 1, Int32, Span: indexer), indexer)],
        };

        var code = Emit(loop, []);

        Assert.DoesNotContain(code, static instruction => instruction.Operation == CilOperation.LoadArrayLength);
        Assert.Single(code, static instruction => instruction.Operation == CilOperation.DivideUnsigned);
        var store = code.FindLastIndex(static instruction => instruction.Operation == CilOperation.Call);
        Assert.Equal(
            [
                (Written.Operation, Written.Operand), (CilOperation.LoadLocal, new CilOperand.Index(0)),
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(2)), (CilOperation.Add, new CilOperand.None()),
                (CilOperation.ConvertNativeUInt, new CilOperand.None()),
            ],
            code[(store - 5)..store].Select(static instruction => (instruction.Operation, instruction.Operand)));
    }

    // A test ahead of a loop around this one covered every access, or else they are all tested here.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void AddressesAlreadyTestedAreNotTestedAgain(bool both, int tests)
    {
        var indexer = new SpanIndexer(I(CilOperation.Call, new CilOperand.None()), null, NonZero: true);
        var loop = Loop([], []) with
        {
            Stores = [new Store(Written, 0, Int32, new Element(Written, 1, Int32, Span: indexer), indexer with { NonZero = both })],
        };

        Assert.Equal(tests, Emit(loop, []).Count(static instruction => instruction.Operation == CilOperation.DivideUnsigned));
    }

    // One check of a span's length for each index, however many accesses made it.
    [Fact]
    public void ARepeatedIndexCheckIsMadeOnce()
    {
        var length = I(CilOperation.LoadLocal, new CilOperand.Index(3));
        List<CilInstruction> Checked(params int[] offsets) =>
            Emit(Loop([], []) with { Checks = [.. offsets.Select((offset, index) => new Check(offset, length with { Offset = index }))] }, []);

        Assert.Equal(Checked(0).Count, Checked(0, 0).Count);
        Assert.NotEqual(Checked(0).Count, Checked(0, 1).Count);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ElementwiseLoopPrefixEmitter(null!, new Hazards([]), new HazardTests()));
        Assert.Throws<ArgumentNullException>(() => new ElementwiseLoopPrefixEmitter(new Methods(), null!, new HazardTests()));
        Assert.Throws<ArgumentNullException>(() => new ElementwiseLoopPrefixEmitter(new Methods(), new Hazards([]), null!));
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
            [new Store(Written, 0, Int32, new Element(Read, 0, Int32))], [], aliases, copies, CliValueKind.I4, [], []);

    private static List<CilInstruction> Emit(ElementwiseLoop loop, List<ElementwiseHazard> hazards, HazardTests? tests = null)
    {
        var kinds = ImmutableArray.CreateBuilder<CliValueKind>();
        kinds.AddRange(Enumerable.Repeat(CliValueKind.I4, 4));
        var types = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        types.AddRange(Enumerable.Repeat(Int32, 4));
        return new ElementwiseLoopPrefixEmitter(new Methods(), new Hazards(hazards), tests ?? new()).Emit(Test, loop, kinds, types, out _);
    }

    private static CilInstruction I(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    private sealed class Hazards(List<ElementwiseHazard> hazards) : IElementwiseHazardFinder
    {
        public List<ElementwiseHazard>? Find(List<Store> stores, List<Fold> folds, Dictionary<int, Element> copies) => hazards;
    }

    // Marks each test with a nop.
    private sealed class HazardTests : IElementwiseHazardTestEmitter
    {
        public List<(ElementwiseHazard Hazard, CilOperand.BranchTarget Scalar)> Tested { get; } = [];

        public void Emit(ElementwiseVectorCode code, IEnumerable<ElementwiseHazard> hazards, CilOperand.BranchTarget scalar)
        {
            foreach (var hazard in hazards)
            {
                Tested.Add((hazard, scalar));
                code.Add(CilOperation.Nop);
            }
        }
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
