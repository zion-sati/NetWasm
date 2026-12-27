// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

// The counter is local 0. Locals 1 and 2 are written in the body, and arguments 0 and 1 are int arrays.
public sealed class ElementwiseBodyParserTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int16 = CliTypeIdentity.Primitive("i2", CliValueKind.I4);

    // An element knows how many of the body's stores ran before it was read, whether a store, a fold or a copy uses it.
    [Fact]
    public void ElementsRecordTheStoresBeforeThem()
    {
        var body = Parse(
        [
            .. Element(1), I(CilOperation.StoreLocal, new CilOperand.Index(2)),
            Argument(0), Counter(), .. Element(1), I(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)),
            .. Fold(CilOperation.Add, Element(0)),
            Argument(1), Counter(), .. Element(0), I(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(Int32)),
        ])!;

        Assert.Equal(0, body.Copies[2].StoresBefore);
        Assert.Equal([0, 1], body.Stores.Select(static store => Assert.IsType<Element>(store.Value).StoresBefore));
        Assert.Equal(1, Assert.IsType<Element>(Assert.Single(body.Folds).Value).StoresBefore);
    }

    // Values the loop does not change are computed ahead of it, with everything applied to them.
    [Theory]
    [InlineData("a float", new[] { CilOperation.LoadFloat32 }, CliValueKind.F4)]
    [InlineData("an argument as a float", new[] { CilOperation.LoadArgument, CilOperation.ConvertFloat32 }, CliValueKind.F4)]
    [InlineData("an argument negated", new[] { CilOperation.LoadArgument, CilOperation.Negate }, CliValueKind.Unknown)]
    [InlineData("an argument shifted", new[] { CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.ShiftLeft }, CliValueKind.Unknown)]
    public void UnchangedValuesAreHoistedWhole(string value, CilOperation[] operations, CliValueKind kind)
    {
        CilInstruction[] code = value switch
        {
            "a float" => [I(CilOperation.LoadFloat32, new CilOperand.ConstantF4(2))],
            "an argument as a float" => [Argument(2), I(CilOperation.ConvertFloat32)],
            "an argument negated" => [Argument(2), I(CilOperation.Negate)],
            _ => [Argument(2), Constant(3), I(CilOperation.ShiftLeft)],
        };

        var stored = Assert.IsType<Invariant>(Assert.Single(Parse(Store([Argument(0)], [Counter()], code))!.Stores).Value);

        Assert.Equal(operations, stored.Code.Select(static instruction => instruction.Operation));
        Assert.Equal(kind, stored.Kind);
    }

    // A store is an array's, which one instruction pushes, at the counter plus a small constant.
    [Theory]
    [InlineData("an argument as the index")]
    [InlineData("a constant index")]
    [InlineData("an index past the largest offset")]
    [InlineData("a constant as the array")]
    [InlineData("a converted argument as the array")]
    [InlineData("a long as the array")]
    [InlineData("shorts")]
    public void OtherStoresAreRefused(string shape)
    {
        CilInstruction[] array = [Argument(0)], index = [Counter()], value = [Constant(1)];

        Assert.NotNull(Parse(Store(array, index, value)));
        Assert.Null(Parse(shape switch
        {
            "an argument as the index" => Store(array, [Argument(2)], value),
            "a constant index" => Store(array, [Constant(1)], value),
            "an index past the largest offset" => Store(array, [Counter(), Constant(65536), I(CilOperation.Add)], value),
            "a constant as the array" => Store([Constant(0)], index, value),
            "a converted argument as the array" => Store([Argument(2), I(CilOperation.ConvertInt64)], index, value),
            "a long as the array" => Store([I(CilOperation.LoadInt64, new CilOperand.ConstantI8(0))], index, value),
            _ => Store(array, index, value, Int16),
        }));
    }

    // A local folds what is added to it, or combined bit by bit, on either side.
    [Theory]
    [InlineData(CilOperation.Add, true)]
    [InlineData(CilOperation.BitwiseAnd, true)]
    [InlineData(CilOperation.BitwiseOr, true)]
    [InlineData(CilOperation.BitwiseXor, true)]
    [InlineData(CilOperation.Subtract, false)]
    [InlineData(CilOperation.Multiply, false)]
    [InlineData(CilOperation.Divide, false)]
    public void LocalsFoldOperationsThatRegroup(CilOperation operation, bool folds)
    {
        foreach (var body in new[] { Fold(operation, Element(0)), Assign([.. Element(0), Local(1), I(operation)]) })
        {
            var parsed = Parse(body);

            Assert.Equal(folds, parsed is not null);
            if (parsed is null) continue;
            var fold = Assert.Single(parsed.Folds);
            Assert.Equal((1, operation), (fold.Local, fold.Operation));
            Assert.IsType<Element>(fold.Value);
        }
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("the counter")]
    [InlineData("another local plus an element")]
    [InlineData("an element plus another local")]
    public void OtherLocalStoresAreRefused(string shape) => Assert.Null(Parse(shape switch
    {
        "nothing" => Assign([]),
        "the counter" => [Constant(1), I(CilOperation.StoreLocal, new CilOperand.Index(0))],
        "another local plus an element" => Assign([Local(2), .. Element(0), I(CilOperation.Add)]),
        _ => Assign([.. Element(0), Local(2), I(CilOperation.Add)]),
    }));

    // y = value, where y holds nothing yet, makes y the value for what reads it later.
    [Fact]
    public void ALocalHoldsAValueOfItsIteration()
    {
        var parsed = Parse(
        [
            .. Hold(2, [.. Element(0), Constant(3), I(CilOperation.Multiply)]),
            .. Fold(CilOperation.Add, [Local(2), Local(2), I(CilOperation.BitwiseXor)]),
        ])!;

        var held = Assert.IsType<Binary>(Assert.Single(parsed.Values).Value);
        Assert.Equal(CilOperation.Multiply, held.Operation);
        Assert.Equal(new Binary(CilOperation.BitwiseXor, held, held), Assert.Single(parsed.Folds).Value);
        Assert.Empty(parsed.Copies);
    }

    [Theory]
    [InlineData("a constant", true)]
    [InlineData("an argument", true)]
    [InlineData("the sum", false)]
    [InlineData("the sum plus an element", false)]
    [InlineData("an index", false)]
    [InlineData("a span element's address", false)]
    [InlineData("a second value", false)]
    [InlineData("a value after a read", false)]
    [InlineData("the walking reference", false)]
    public void OnlyAValueOfItsOwnIterationIsHeld(string value, bool held)
    {
        CilInstruction[] tripled = [.. Element(0), Constant(3), I(CilOperation.Multiply)];
        CilInstruction[] body = value switch
        {
            "a constant" => Hold(2, [Constant(5)]),
            "an argument" => Hold(2, [Argument(2)]),
            "the sum" => Hold(2, [Local(1)]),
            "the sum plus an element" => Hold(2, [Local(1), .. Element(0), I(CilOperation.Add)]),
            "an index" => Hold(2, [Counter(), I(CilOperation.ConvertNativeInt)]),
            "a span element's address" => Hold(2, [Argument(0), Counter(), SpanItem]),
            "a second value" => [.. Hold(2, tripled), .. Hold(2, tripled)],
            "a value after a read" => [.. Fold(CilOperation.Add, [Local(2)]), .. Hold(2, tripled)],
            _ => Hold(2, [Local(3), I(CilOperation.Negate)]),
        };

        var parsed = new ElementwiseBodyParser(new OperandCalledMethodResolver(), new PureMathCallClassifier()).Parse(body, 0, [0, 1, 2, 3], reference: 3);

        Assert.Equal(held, parsed is not null);
        if (held) Assert.Equal([2], parsed!.Values.Keys);
    }

    // y1 = y0 * y0, y2 = y1 * y1 and so on: each squares the number of nodes the last one's value emits, and the code
    // repeated is no longer than the body. A chain whose values are read once repeats nothing at any length.
    [Theory]
    [InlineData(2, true, true)]
    [InlineData(40, true, false)]
    [InlineData(40, false, true)]
    public void ValuesReadTwiceByValuesReadTwiceAreRefused(int length, bool twice, bool taken)
    {
        var body = Hold(1, [.. Element(0), Constant(3), I(CilOperation.Multiply)]).ToList();
        for (var local = 2; local <= length; local++)
            body.AddRange(Hold(local, [Local(local - 1), twice ? Local(local - 1) : Constant(5), I(CilOperation.Multiply)]));

        var parsed = new ElementwiseBodyParser(new OperandCalledMethodResolver(), new PureMathCallClassifier())
            .Parse([.. body], 0, [.. Enumerable.Range(0, length + 1)]);

        Assert.Equal(taken, parsed is not null);
    }

    // A test ahead of a loop around this one marks the addresses it covered.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASpanElementKnowsWhetherItsAddressWasTested(bool marked)
    {
        var item = marked ? new[] { SpanItem, Marked } : [SpanItem];
        var body = Parse(Assign([Local(1), Argument(0), Counter(), .. item, I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add)]))!;

        Assert.Equal(marked, Assert.IsType<Element>(Assert.Single(body.Folds).Value).Span!.NonZero);
    }

    // The mark is no other call on an element's address, nor is an address the loop does not compute marked.
    [Fact]
    public void OnlyTheMarkGivesAnAddressBack()
    {
        Assert.Null(Parse(Assign([Local(1), Argument(0), Counter(), SpanItem, CoreLib("NonZeroAddress", "Else", 1), I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add)])));
        Assert.Null(Parse(Assign([Local(1), Argument(0), Counter(), SpanItem, CoreLib("Unsafe", "Of", 1), I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add)])));
        Assert.Null(Parse(Assign([Local(1), Argument(0), Counter(), SpanItem, I(CilOperation.Call), I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add)])));
        Assert.Null(Parse(Assign([Local(1), Argument(0), Marked, I(CilOperation.LoadObject, new CilOperand.TypeIdentity(Int32)), I(CilOperation.Add)])));
    }

    // A span's index check reads its length from an argument, or as a constant where the span's length is fixed.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnIndexCheckReadsALengthOfOneInstruction(bool isFixed)
    {
        var length = isFixed ? Constant(40) : Argument(2);
        var throws = new CilInstruction(8, 9, CilOperation.Throw, new CilOperand.None());

        var body = Parse(
        [
            Counter(), length, I(CilOperation.BranchIfLessThanUnsigned, new CilOperand.BranchTarget(9)),
            CoreLib("ThrowHelper", "Throw", 0), throws,
            .. Fold(CilOperation.Add, Element(0)).Select(static instruction => instruction with { Offset = 9 }),
        ])!;

        var check = Assert.Single(body.Checks);
        Assert.Equal(0, check.Offset);
        Assert.Equal((length.Operation, length.Operand), (check.Length.Operation, check.Length.Operand));
    }

    private static readonly CilInstruction SpanItem = CoreLib("Unsafe", "Add", 2);
    private static readonly CilInstruction Marked = CoreLib("NonZeroAddress", "Of", 1);

    private static CilInstruction CoreLib(string type, string name, int parameters)
    {
        var assembly = new AssemblyIdentity("NetWasm.CoreLib");
        var reference = CliTypeIdentity.ManagedByReference(Int32);
        var signature = new MethodSignatureModel(reference, [.. new[] { reference, Int32 }.Take(parameters)]);
        return I(CilOperation.Call, new CilOperand.MethodInstance(new(
            new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), name, true, signature, 1),
            CliTypeIdentity.Named(assembly, "System.Runtime.CompilerServices", type, isValueType: false), [Int32], signature)));
    }

    private static ElementwiseBody? Parse(CilInstruction[] body) =>
        new ElementwiseBodyParser(new OperandCalledMethodResolver(), new PureMathCallClassifier()).Parse(body, 0, [0, 1, 2]);

    private static CilInstruction[] Store(CilInstruction[] array, CilInstruction[] index, CilInstruction[] value, CliTypeIdentity? type = null) =>
        [.. array, .. index, .. value, I(CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(type ?? Int32))];

    private static CilInstruction[] Fold(CilOperation operation, CilInstruction[] value) => Assign([Local(1), .. value, I(operation)]);

    private static CilInstruction[] Assign(CilInstruction[] value) => [.. value, I(CilOperation.StoreLocal, new CilOperand.Index(1))];

    private static CilInstruction[] Hold(int local, CilInstruction[] value) => [.. value, I(CilOperation.StoreLocal, new CilOperand.Index(local))];

    private static CilInstruction[] Element(int array) =>
        [Argument(array), Counter(), I(CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Int32))];

    private static CilInstruction Counter() => Local(0);

    private static CilInstruction Local(int index) => I(CilOperation.LoadLocal, new CilOperand.Index(index));

    private static CilInstruction Argument(int index) => I(CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Constant(int value) => I(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction I(CilOperation operation, CilOperand? operand = null) => new(0, 0, operation, operand ?? new CilOperand.None());
}
