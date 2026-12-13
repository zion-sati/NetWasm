// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An access that reached an address proves an address of the same slots from 0 to 64 KiB above it non-null: in its block,
// in the blocks only it enters, and past a store of a slot plus a constant. Each case marks its reads: proven, not proven,
// or not asked about (null). r is argument 1, a managed address; i is local 1, a native int; elements are 8 bytes.
public sealed partial class ByRefNullCheckPlannerTests
{
    // A struct of unknown size.
    private static CilOperand Sized => new CilOperand.TypeIdentity(Pair);

    private static CilOperand NativeValue => new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("nativeint", Native));

    private static CilOperand UnsignedNativeValue => new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("nativeuint", Native));

    // Properties, built when read: the other part's static fields they use may not be set while this part's are.
    private static Dictionary<string, Op[]> Reached => new()
    {
        { "unrolled reads", [.. Element(), Load(false), Pop(), .. Element(1), Load(true), Pop(), .. Element(2), Load(true), Pop(),
            .. Element(3), Load(true), Pop(), Ret()] },
        { "unrolled writes", [.. Element(), Constant(7), Write(false), .. Element(1), Constant(7), Write(true), Ret()] },
        { "an inlined argument's local", [.. Element(), StoreLocal(3), Local(3, Address), Load(false), Pop(), .. Element(1), Load(true),
            Pop(), Ret()] },
        { "a local's value carried on", [.. Element(), StoreLocal(3), Argument(2, Integer), BranchIfFalse(12), Local(3, Address),
            Load(false), Pop(), .. Element(1), Load(true), Pop(), Ret()] },
        { "a local's value moved by a step", [.. Element(), StoreLocal(3), .. Step(1), Local(3, Address), Load(false), Pop(),
            .. Element(), Load(true), Pop(), Ret()] },
        { "native int reads", [.. Element(), new(CilOperation.LoadObject, NativeValue, 1, Native, false), Pop(), .. Element(1),
            Load(true), Pop(), Ret()] },
        { "native uint reads", [.. Element(), new(CilOperation.LoadObject, UnsignedNativeValue, 1, Native, false), Pop(),
            .. Element(1), Load(true), Pop(), Ret()] },
        { "an offset of the reached address", [.. Element(), Load(false), Pop(), .. Element(), Constant(1), Invoke(AddElements),
            Load(true), Pop(), Ret()] },
        { "an offset of the argument read", [Argument(1, Address), Load(false), Pop(), Argument(1, Address), Constant(2),
            Invoke(AddElements), Load(true), Pop(), Ret()] },
        { "64 KiB of bytes above", [.. Bytes(0), Load(false), Pop(), .. Bytes(65_536), Load(true), Pop(), Ret()] },
        { "a multiplied index", [.. Scaled(0), Load(false), Pop(), .. Scaled(8), Load(true), Pop(), Ret()] },
        { "a retyped address", [.. Element(), Load(false), Pop(), .. Element(1), Invoke(Retype), Load(true), Pop(), Ret()] },
        { "the block only it enters", [.. Element(), Load(false), BranchIfFalse(2), Ret(), .. Element(1), Load(true), Pop(), Ret()] },
        { "past the index's step", [.. Element(), Load(false), Pop(), .. Step(4), .. Element(), Load(true), Pop(), Ret()] },
        { "a raw address add", [Argument(1, Address), Local(1, Native), Arithmetic(CilOperation.Add, Address), Load(false), Pop(),
            Argument(1, Address), Local(1, Native), Arithmetic(CilOperation.Add, Address), Constant(4), Arithmetic(CilOperation.Add, Address),
            Load(true), Pop(), Ret()] },
        { "a multiplier first", [.. Scaled(0), Load(false), Pop(), Argument(1, Address), Constant(8), Widen(), Local(1, Native),
            Arithmetic(CilOperation.Multiply, Native), Constant(16), Widen(), Arithmetic(CilOperation.Add, Native), Invoke(AddBytes),
            Load(true), Pop(), Ret()] },
        { "a widened native index", [Argument(1, Address), Local(1, Native), Widen(), Invoke(AddNativeElements), Load(false), Pop(),
            .. Element(1), Load(true), Pop(), Ret()] },
        { "a long constant", [.. Wide(4_294_967_296), Load(false), Pop(), .. Wide(4_294_967_304), Load(true), Pop(), Ret()] },
        { "an address computed before a step back", [.. Element(), .. Step(-2), .. Element(), Load(false), Pop(), Load(true), Pop(),
            Ret()] },
    };

    private static Dictionary<string, Op[]> Unreached => new()
    {
        { "below", [.. Element(1), Load(false), Pop(), .. Element(), Load(false), Pop(), Ret()] },
        { "past 64 KiB", [.. Bytes(0), Load(false), Pop(), .. Bytes(65_537), Load(false), Pop(), Ret()] },
        { "the address stored", [.. Element(), Load(false), Pop(), Argument(3, Address), StoreArgument(1), .. Element(1), Load(false),
            Pop(), Ret()] },
        { "the index stored", [.. Element(), Load(false), Pop(), Argument(2, Native), StoreLocal(1), .. Element(1), Load(false), Pop(),
            Ret()] },
        { "a reach computed before a step back", [.. Element(), .. Step(-2), Load(false), Pop(), .. Element(1), Load(false), Pop(),
            Ret()] },
        { "a join", [.. Element(), Load(false), Pop(), Argument(2, Integer), BranchIfFalse(3), Argument(2, Integer), Pop(),
            .. Element(1), Load(false), Pop(), Ret()] },
        { "an unaligned read", [.. Element(), Unaligned(), Load(null), Pop(), .. Element(1), Load(false), Pop(), Ret()] },
        { "a field read", [.. Element(), new(CilOperation.LoadField, Field, 1, Integer), Pop(), .. Element(1), Load(false), Pop(),
            Ret()] },
        { "a read of unknown size", [.. Element(), new(CilOperation.LoadObject, Sized, 1, CliValueKind.ValueType), Pop(),
            .. Element(1), Load(false), Pop(), Ret()] },
        { "another address", [.. Element(), Load(false), Pop(), Argument(3, Address), Local(1, Native), Constant(1), Widen(),
            Arithmetic(CilOperation.Add, Native), Invoke(AddNativeElements), Load(false), Pop(), Ret()] },
        { "another element size", [.. Element(), Load(false), Pop(), Argument(1, Address), Local(1, Native), Constant(8), Widen(),
            Arithmetic(CilOperation.Add, Native), Invoke(AddBytes), Load(false), Pop(), Ret()] },
        { "an int32 index", [Argument(1, Address), Local(1, Integer), Invoke(AddElements), Load(false), Pop(), Argument(1, Address),
            Local(1, Integer), Constant(1), Arithmetic(CilOperation.Add, Integer), Invoke(AddElements), Load(false), Pop(), Ret()] },
        { "a widened int32 index", [Argument(1, Address), Local(1, Integer), Widen(), Invoke(AddNativeElements), Load(false), Pop(),
            Argument(1, Address), Local(1, Integer), Constant(1), Arithmetic(CilOperation.Add, Integer), Widen(),
            Invoke(AddNativeElements), Load(false), Pop(), Ret()] },
        { "a negative int32 in a native add", [Argument(1, Address), Local(1, Native), Constant(-1),
            Arithmetic(CilOperation.Add, Native), Invoke(AddNativeElements), Load(false), Pop(), .. Element(), Load(false), Pop(), Ret()] },
        { "an unsigned widening of a negative int32", [Argument(1, Address), Local(1, Native), Constant(-1), WidenUnsigned(),
            Arithmetic(CilOperation.Add, Native), Invoke(AddNativeElements), Load(false), Pop(), .. Element(), Load(false), Pop(), Ret()] },
        { "an int32 add that wraps", [Argument(1, Address), Constant(int.MaxValue), Constant(1), Arithmetic(CilOperation.Add, Integer),
            Invoke(AddElements), Load(false), Pop(), Argument(1, Address), Constant(int.MaxValue), Invoke(AddElements), Constant(2),
            Invoke(AddElements), Load(false), Pop(), Ret()] },
        { "a product of two slots", [Argument(1, Address), Local(1, Native), Local(1, Native), Arithmetic(CilOperation.Multiply, Native),
            Invoke(AddBytes), Load(false), Pop(), Argument(1, Address), Local(1, Native), Local(1, Native),
            Arithmetic(CilOperation.Multiply, Native), Constant(8), Widen(), Arithmetic(CilOperation.Add, Native), Invoke(AddBytes),
            Load(false), Pop(), Ret()] },
        { "an address computed before a store", [.. Element(), Argument(2, Native), StoreLocal(1), .. Element(), Load(false), Pop(),
            Load(false), Pop(), Ret()] },
        { "a local's value after its index changes", [.. Element(), StoreLocal(3), Argument(2, Native), StoreLocal(1), Local(3, Address),
            Load(false), Pop(), .. Element(1), Load(false), Pop(), Ret()] },
        { "an index read from memory", [.. Element(), Load(false), StoreLocal(1), .. Element(1), Load(false), Pop(), Ret()] },
        { "a local stored over", [.. Element(), StoreLocal(3), Argument(2, Address), StoreLocal(3), Local(3, Address), Load(false), Pop(),
            .. Element(1), Load(false), Pop(), Ret()] },
        { "an exposed address", [.. Element(), Load(false), Pop(), new(CilOperation.LoadArgumentAddress, Index(1), 0, Address), Pop(),
            .. Element(1), Load(false), Pop(), Ret()] },
    };

    // Shapes whose int32 arithmetic wraps at 32 bits, which wasm64's addresses do not: checked there, exact on wasm32.
    private static HashSet<string> Int32Wraps =>
        ["an int32 index", "a widened int32 index", "a negative int32 in a native add", "an unsigned widening of a negative int32",
            "an int32 add that wraps"];

    // On wasm32 an int32 is native width, so its sums, widenings and steps are followed as a native int's are.
    private static Dictionary<string, Op[]> Wasm32 => new()
    {
        { "a negative int32 in a native add, on wasm32", [Argument(1, Address), Local(1, Native), Constant(-1),
            Arithmetic(CilOperation.Add, Native), Invoke(AddNativeElements), Load(false), Pop(), .. Element(), Load(true), Pop(), Ret()] },
        { "an unsigned widening of a negative int32, on wasm32", [Argument(1, Address), Local(1, Native), Constant(-1), WidenUnsigned(),
            Arithmetic(CilOperation.Add, Native), Invoke(AddNativeElements), Load(false), Pop(), .. Element(), Load(true), Pop(), Ret()] },
        { "an int32 add that wraps, on wasm32", [Argument(1, Address), Constant(int.MaxValue), Constant(1),
            Arithmetic(CilOperation.Add, Integer), Invoke(AddElements), Load(false), Pop(), Argument(1, Address), Constant(int.MaxValue),
            Invoke(AddElements), Constant(2), Invoke(AddElements), Load(true), Pop(), Ret()] },
        { "an int32 index, on wasm32", [Argument(1, Address), Local(1, Integer), Invoke(AddElements), Load(false), Pop(),
            Argument(1, Address), Local(1, Integer), Constant(1), Arithmetic(CilOperation.Add, Integer), Invoke(AddElements), Load(true),
            Pop(), Ret()] },
        { "a widened int32 index, on wasm32", [Argument(1, Address), Local(1, Integer), Widen(), Invoke(AddNativeElements),
            Load(false), Pop(), Argument(1, Address), Local(1, Integer), Constant(1), Arithmetic(CilOperation.Add, Integer), Widen(),
            Invoke(AddNativeElements), Load(true), Pop(), Ret()] },
        { "an int32 index stepped, on wasm32", [Argument(1, Address), Local(2, Integer), Invoke(AddElements), Load(false), Pop(),
            Local(2, Integer), Constant(1), Arithmetic(CilOperation.Add, Integer), StoreLocal(2), Argument(1, Address), Local(2, Integer),
            Invoke(AddElements), Load(true), Pop(), Ret()] },
    };

    public static TheoryData<string, int> Shapes()
    {
        var shapes = new TheoryData<string, int>();
        foreach (var shape in Reached.Keys.Concat(Unreached.Keys))
        {
            shapes.Add(shape, 8);
            if (!Int32Wraps.Contains(shape)) shapes.Add(shape, 4);
        }
        foreach (var shape in Wasm32.Keys) shapes.Add(shape, 4);
        return shapes;
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AReachedAddressProvesAbove(string shape, int nativeIntegerSize)
    {
        var (flow, marked, expected) = Straight(Reached.GetValueOrDefault(shape) ?? Unreached.GetValueOrDefault(shape) ?? Wasm32[shape]);

        Assert.Equal(expected.Order(), Plan(flow, nativeIntegerSize).Intersect(marked).Order());
    }

    // A leave that runs a finally on the way does not carry what its block reached to its target: the finally may store
    // the slots. try { r[i]; leave } finally { endfinally } r[i + 1]
    [Fact]
    public void ALeaveThatRunsAFinallyCarriesNothing()
    {
        Op[] code = [.. Element(), Load(false), Pop(), Leave(2), new(CilOperation.EndFinally, None, 0, null), .. Element(1), Load(false),
            Pop(), Ret()];
        var (flow, marked, expected) = Straight(code,
            [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 6, 6, 1, null, null)]);

        Assert.Equal(expected.Order(), Plan(flow).Intersect(marked).Order());
    }

    // A load that ends its block (a ternary's arm, falling into the join) passes its value only on the stack, which a
    // join does not carry: r[i]; i = c ? i : i; r[i + 1] keeps its check.
    [Fact]
    public void ALoadEndingItsBlockCarriesNothingPastTheJoin()
    {
        var flow = Flow(
            [(CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(1)), Call(AddNativeElements), (CilOperation.LoadObject, Value),
                (CilOperation.Pop, None), (CilOperation.LoadArgument, Index(2)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(9)),
                (CilOperation.LoadLocal, Index(1)), (CilOperation.Branch, new CilOperand.BranchTarget(10)), (CilOperation.LoadLocal, Index(1)),
                (CilOperation.StoreLocal, Index(1)), (CilOperation.LoadArgument, Index(1)), (CilOperation.LoadLocal, Index(1)),
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.ConvertNativeInt, None), (CilOperation.Add, None),
                Call(AddNativeElements), (CilOperation.LoadObject, Value), (CilOperation.Pop, None), (CilOperation.Return, None)],
            [[], [Address], [Address, Native], [Address], [Integer], [], [Integer], [], [Native], [], [Native], [], [Address],
                [Address, Native], [Address, Native, Integer], [Address, Native, Native], [Address, Native], [Address], [Integer], []]);

        Assert.DoesNotContain(17, Plan(flow, 8));
        Assert.DoesNotContain(17, Plan(flow, 4));
    }

    // One instruction: what it pops and pushes, and for a read or write whether the planner should prove its address.
    public readonly record struct Op(CilOperation Operation, CilOperand Operand, int Pops, CliValueKind? Pushes, bool? Proven = null,
        int? Branch = null)
    {
        public override string ToString() => Operation.ToString();
    }

    // r + 8 * (i + k), as Unsafe.Add(ref r, i + k) over 8-byte elements.
    private static Op[] Element(int k = 0) => k == 0
        ? [Argument(1, Address), Local(1, Native), Invoke(AddNativeElements)]
        : [Argument(1, Address), Local(1, Native), Constant(k), Widen(), Arithmetic(CilOperation.Add, Native), Invoke(AddNativeElements)];

    // r + i + k, as Unsafe.AddByteOffset(ref r, i + k).
    private static Op[] Bytes(int k) =>
        [Argument(1, Address), Local(1, Native), Constant(k), Widen(), Arithmetic(CilOperation.Add, Native), Invoke(AddBytes)];

    // r + 8 * i + k, the index multiplied first.
    private static Op[] Scaled(int k) =>
        [Argument(1, Address), Local(1, Native), Constant(8), Widen(), Arithmetic(CilOperation.Multiply, Native), Constant(k), Widen(),
            Arithmetic(CilOperation.Add, Native), Invoke(AddBytes)];

    // r + i + k for an int64 k, as Unsafe.AddByteOffset(ref r, i + (nint)k).
    private static Op[] Wide(long k) =>
        [Argument(1, Address), Local(1, Native), new(CilOperation.LoadInt64, new CilOperand.ConstantI8(k), 0, Long), Widen(),
            Arithmetic(CilOperation.Add, Native), Invoke(AddBytes)];

    // i += k (a step back for a negative k, as a subtraction).
    private static Op[] Step(int k) =>
        [Local(1, Native), Constant(Math.Abs(k)), Widen(), Arithmetic(k < 0 ? CilOperation.Subtract : CilOperation.Add, Native),
            StoreLocal(1)];

    private static Op Argument(int index, CliValueKind kind) => new(CilOperation.LoadArgument, Index(index), 0, kind);

    private static Op Local(int index, CliValueKind kind) => new(CilOperation.LoadLocal, Index(index), 0, kind);

    private static Op Constant(int value) => new(CilOperation.LoadInt32, new CilOperand.ConstantI4(value), 0, Integer);

    private static Op Widen() => new(CilOperation.ConvertNativeInt, None, 1, Native);

    private static Op WidenUnsigned() => new(CilOperation.ConvertNativeUInt, None, 1, Native);

    private static Op Arithmetic(CilOperation operation, CliValueKind result) => new(operation, None, 2, result);

    private static Op Invoke(MethodInstanceModel method) =>
        new(CilOperation.Call, new CilOperand.MethodInstance(method), method.Signature.ParameterTypes.Length, method.Signature.ReturnType);

    private static Op Load(bool? proven) => new(CilOperation.LoadObject, Value, 1, Integer, proven);

    private static Op Write(bool? proven) => new(CilOperation.StoreObject, Value, 2, null, proven);

    private static Op Unaligned() => new(CilOperation.Unaligned, Index(1), 0, null);

    private static Op Pop() => new(CilOperation.Pop, None, 1, null);

    private static Op StoreLocal(int index) => new(CilOperation.StoreLocal, Index(index), 1, null);

    private static Op StoreArgument(int index) => new(CilOperation.StoreArgument, Index(index), 1, null);

    private static Op Ret() => new(CilOperation.Return, None, 0, null);

    // A branch to the instruction `forward` after it.
    private static Op BranchIfFalse(int forward) => new(CilOperation.BranchIfFalse, None, 1, null, Branch: forward);

    private static Op Leave(int forward) => new(CilOperation.Leave, None, 0, null, Branch: forward);

    // The code with the stack each instruction starts with, followed in order (each branch target's stack is the one the
    // code before it leaves), and the offsets of its marked accesses and of those marked proven.
    private static (ValidatedControlFlowGraph Flow, ImmutableHashSet<int> Marked, ImmutableHashSet<int> Expected) Straight(
        Op[] code, ImmutableArray<CilExceptionRegion> regions = default)
    {
        var stacks = new List<ImmutableArray<CliValueKind>>();
        var stack = ImmutableArray<CliValueKind>.Empty;
        foreach (var op in code)
        {
            stacks.Add(stack);
            stack = stack.RemoveRange(stack.Length - op.Pops, op.Pops);
            if (op.Pushes is { } pushed) stack = stack.Add(pushed);
        }
        var instructions = code.Select((op, offset) =>
            (op.Operation, op.Branch is { } forward ? new CilOperand.BranchTarget(offset + forward) : op.Operand)).ToArray();
        var marked = code.Select((op, offset) => (op, offset)).Where(entry => entry.op.Proven is not null);
        return (Flow(instructions, [.. stacks], regions: regions), [.. marked.Select(entry => entry.offset)],
            [.. marked.Where(entry => entry.op.Proven == true).Select(entry => entry.offset)]);
    }
}
