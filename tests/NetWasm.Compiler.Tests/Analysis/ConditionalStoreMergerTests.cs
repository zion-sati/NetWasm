// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// `if (c) s.f = a; else s.f = b;` keeps each arm's value and stores it once where the arms meet.
public sealed class ConditionalStoreMergerTests
{
    private static readonly EntityKey Count = new(Assembly, 0x04000001);
    private static readonly EntityKey Other = new(Assembly, 0x04000002);
    private static readonly EntityKey Struct = new(Assembly, 0x04000003);
    private static readonly CilInstruction Slot = Argument(1);
    private static readonly CilInstruction One = Constant(1);
    private static readonly CilInstruction Two = Constant(2);

    [Fact]
    public void ArmsThatStoreOneFieldOfOneObjectStoreOnce()
    {
        var rewritten = Merger().Rewrite(Body(Object([One], [Two])));

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.Branch, CilOperation.LoadInt32,
             CilOperation.StoreLocal, CilOperation.LoadArgument, CilOperation.LoadLocal, CilOperation.StoreField, CilOperation.LoadInt32,
             CilOperation.Return],
            Operations(rewritten));
        Assert.Equal([CliValueKind.I4, CliValueKind.I4], rewritten.Locals);
        // The condition jumps to the second value, and the first value to the store.
        Assert.Equal(new CilOperand.BranchTarget(rewritten.Instructions[4].Offset), rewritten.Instructions[1].Operand);
        Assert.Equal(new CilOperand.BranchTarget(rewritten.Instructions[5].Offset), rewritten.Instructions[3].Operand);
        Assert.Equal(new CilOperand.Index(1), rewritten.Instructions[5].Operand);
    }

    [Fact]
    public void ArmsThatStoreOneStaticFieldStoreOnce() => Assert.Equal(
        [CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.Branch, CilOperation.LoadInt32,
         CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.StoreStaticField, CilOperation.LoadInt32, CilOperation.Return],
        Operations(Merger().Rewrite(Body(Static([One], [Two])))));

    // `s.f--` reads the field through a copy of the object: the copy is the slot, read again.
    [Fact]
    public void ACopyOfTheObjectReadsTheSlot()
    {
        CilInstruction[] decrement = [Plain(CilOperation.Duplicate), Load(CilOperation.LoadField), One, Plain(CilOperation.Subtract)];

        var rewritten = Merger().Rewrite(Body(Object(decrement, decrement)));

        Assert.DoesNotContain(CilOperation.Duplicate, Operations(rewritten));
        Assert.Equal(4, rewritten.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadArgument));
    }

    [Fact]
    public void EachPairOfArmsKeepsAValueOfItsOwn()
    {
        var first = Static([One], [Two])[..^2];
        var rewritten = Merger().Rewrite(Body([.. first, .. Static([One], [Two], first.Length)]));

        Assert.Equal(3, rewritten.Locals.Length);
        Assert.Equal(2, Operations(rewritten).Count(static operation => operation == CilOperation.StoreStaticField));
    }

    public static TheoryData<string> MergedValues() =>
        ["local", "argument", "null", "static field", "double", "field", "negated", "complemented", "converted", "added", "compared"];

    [Theory]
    [MemberData(nameof(MergedValues))]
    public void AValueOfLoadsAndArithmeticMerges(string value) =>
        Assert.Contains(CilOperation.StoreLocal, Operations(Merger().Rewrite(Body(Object(Value(value), Value(value))))));

    [Theory]
    [InlineData("call")]
    [InlineData("two values")]
    [InlineData("add of one value")]
    public void AnyOtherValueStays(string value)
    {
        AssertStays(Object(Value(value), [One]));
        AssertStays(Object([One], Value(value)));
        AssertStays(Static([Plain(CilOperation.Duplicate)], [One]));
    }

    [Fact]
    public void AnotherConditionOrJumpStays()
    {
        AssertStays(With(1, CilOperation.BranchIfTrue, new CilOperand.None()));
        AssertStays(With(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(99)));
        AssertStays(With(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)));
        AssertStays(With(5, CilOperation.Nop, new CilOperand.None()));
        AssertStays(With(5, CilOperation.Branch, new CilOperand.None()));
        AssertStays(With(5, CilOperation.Branch, new CilOperand.BranchTarget(99)));
        AssertStays(With(5, CilOperation.Branch, new CilOperand.BranchTarget(7)));
        // A second jump to the second arm, and one into it.
        AssertStays(With(9, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)));
        AssertStays(With(9, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(7)));
    }

    [Fact]
    public void AnotherStoreStays()
    {
        AssertStays(With(4, CilOperation.StoreArrayElement, new CilOperand.None()));
        AssertStays(With(8, CilOperation.StoreStaticField, new CilOperand.Entity(Count)));
        AssertStays(With(4, CilOperation.StoreField, new CilOperand.None()));
        AssertStays(With(8, CilOperation.StoreField, new CilOperand.None()));
        AssertStays(With(8, CilOperation.StoreField, new CilOperand.Entity(Other)));
        AssertStays(Object([One], [Two], Struct));
    }

    [Fact]
    public void AnotherObjectStays()
    {
        AssertStays(With(2, CilOperation.LoadNull, new CilOperand.None()));
        AssertStays(With(6, CilOperation.LoadLocal, new CilOperand.Index(1)));
        AssertStays(With(6, CilOperation.LoadArgument, new CilOperand.Index(2)));
        var locals = Object([One], [Two]);
        locals[2] = Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(0));
        locals[6] = Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(0));
        Assert.Contains(CilOperation.StoreLocal, Operations(Merger().Rewrite(Body(locals))));
    }

    [Fact]
    public void AProtectedOrDisabledBodyStays()
    {
        var body = Body(Object([One], [Two]));
        Assert.Same(body, Merger(enabled: false).Rewrite(body));
        var guarded = body with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 9, 9, 2, null, null)] };
        Assert.Same(guarded, Merger().Rewrite(guarded));
        Assert.Throws<ArgumentNullException>(() => Merger().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new ConditionalStoreMerger(null!, true));
    }

    private static CilInstruction[] Value(string name) => name switch
    {
        "local" => [Plain(CilOperation.LoadLocal, new CilOperand.Index(0))],
        "argument" => [Argument(0)],
        "null" => [Plain(CilOperation.LoadNull)],
        "static field" => [Load(CilOperation.LoadStaticField)],
        "double" => [Plain(CilOperation.LoadFloat64, new CilOperand.ConstantF8(1))],
        "field" => [Argument(0), Load(CilOperation.LoadField)],
        "negated" => [One, Plain(CilOperation.Negate)],
        "complemented" => [One, Plain(CilOperation.OnesComplement)],
        "converted" => [One, Plain(CilOperation.ConvertInt32)],
        "added" => [One, Two, Plain(CilOperation.Add)],
        "compared" => [One, Two, Plain(CilOperation.CompareEqual)],
        "call" => [Plain(CilOperation.Call)],
        "two values" => [One, Two],
        "add of one value" => [One, Plain(CilOperation.Add)],
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    // if (argument 0) slot.field = first; else slot.field = second; return 0;
    private static CilInstruction[] Object(CilInstruction[] first, CilInstruction[] second, EntityKey? field = null) =>
        Arms([Slot], first, second, Plain(CilOperation.StoreField, new CilOperand.Entity(field ?? Count)), 0);

    private static CilInstruction[] Static(CilInstruction[] first, CilInstruction[] second, int at = 0) =>
        Arms([], first, second, Plain(CilOperation.StoreStaticField, new CilOperand.Entity(Count)), at);

    private static CilInstruction[] Arms(CilInstruction[] slot, CilInstruction[] first, CilInstruction[] second, CilInstruction store, int at)
    {
        var otherwise = at + 2 + slot.Length + first.Length + 2;
        var end = otherwise + slot.Length + second.Length + 1;
        CilInstruction[] code =
        [
            Argument(0), Plain(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(otherwise)),
            .. slot, .. first, store, Plain(CilOperation.Branch, new CilOperand.BranchTarget(end)),
            .. slot, .. second, store, Constant(0), Plain(CilOperation.Return),
        ];
        return [.. code.Select((instruction, index) => instruction with { Offset = at + index, NextOffset = at + index + 1 })];
    }

    private static CilInstruction[] With(int index, CilOperation operation, CilOperand operand)
    {
        var code = Object([One], [Two]);
        code[index] = Instruction(index, operation, operand);
        return code;
    }

    private static CilInstruction Plain(CilOperation operation, CilOperand? operand = null) => Instruction(0, operation, operand);

    private static CilInstruction Argument(int index) => Plain(CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Constant(int value) => Plain(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Load(CilOperation operation) => Plain(operation, new CilOperand.Entity(Count));

    private static CilOperation[] Operations(CilMethodBody body) => [.. body.Instructions.Select(static instruction => instruction.Operation)];

    private static void AssertStays(CilInstruction[] code)
    {
        var body = Body(code);
        Assert.Same(body, Merger().Rewrite(body));
    }

    private static ConditionalStoreMerger Merger(bool enabled = true)
    {
        var facts = new MethodFacts();
        foreach (var (key, kind) in ((EntityKey, CliValueKind)[])[(Count, CliValueKind.I4), (Other, CliValueKind.I4), (Struct, CliValueKind.ValueType)])
        {
            facts.Fields[key] = new(key, TypeKey, "Field", kind, false);
        }
        return new(facts, enabled);
    }
}
