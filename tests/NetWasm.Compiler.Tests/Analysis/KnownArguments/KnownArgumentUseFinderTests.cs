// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class KnownArgumentUseFinderTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 1, 2);
    private static readonly MethodInstanceModel Pass = Method("Pass", 2, 2);
    private static readonly MethodInstanceModel Area = Method("Area", 3, 0, isStatic: false, declaringType: Shape,
        facts: static definition => definition with { IsVirtual = true });
    private static readonly MethodInstanceModel Plain = Method("Plain", 4, 1, isStatic: false, declaringType: Square);

    [Fact]
    public void EachTypeTestIsFoundWithItsType()
    {
        var body = Body(Owner,
            Argument(0, 0), Row(CilOperation.IsInstance, 1, new CilOperand.TypeIdentity(Square)), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.CastClass, 1, new CilOperand.TypeIdentity(Circle)), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.UnboxAny, 1, new CilOperand.TypeIdentity(Shape)), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.UnboxAny, 1, new CilOperand.TypeIdentity(Point)), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        Assert.Equal(
            [
                new(KnownArgumentUseKind.TypeTest, 0, 1, Tested: Square),
                new(KnownArgumentUseKind.Cast, 3, 4, Tested: Circle),
                new(KnownArgumentUseKind.Cast, 6, 7, Tested: Shape),
            ],
            Find(body, 0));
    }

    [Fact]
    public void EachShapeOfUseIsFound()
    {
        var body = Body(Owner,
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(3)),
            Row(CilOperation.Nop, 0),
            Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.CompareGreaterThanUnsigned, 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadNull, 0), Argument(0, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.BranchIfNotEqual, 2, new CilOperand.BranchTarget(19)),
            Row(CilOperation.Nop, 0),
            Row(CilOperation.LoadNull, 0), Argument(0, 1), Calls(CilOperation.Call, Pass, 2), Row(CilOperation.Pop, 1),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Area, 1), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.LoadNull, 1), Calls(CilOperation.CallVirtual, Plain, 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        var uses = Find(body, 0);

        Assert.Equal(
            [
                new(KnownArgumentUseKind.NullTest, 0, 1),
                new(KnownArgumentUseKind.NullComparison, 3, 5, 4),
                new(KnownArgumentUseKind.NullComparison, 7, 9, 8),
                new(KnownArgumentUseKind.NullComparison, 12, 13, 11),
                new(KnownArgumentUseKind.NullBranch, 15, 17, 16),
                new(KnownArgumentUseKind.PassedOn, 20, 21, CalleeArgument: 1, Callee: Pass),
                new(KnownArgumentUseKind.Receiver, 23, 24, Callee: Area),
                // A callvirt of a method that is not virtual is a direct call, with the argument as its receiver.
                new(KnownArgumentUseKind.PassedOn, 26, 28, CalleeArgument: 0, Callee: Plain),
            ],
            uses);
        Assert.Empty(Find(body, 1));
    }

    // A test of the argument with a constant: a comparison or a two-operand branch with ldc.i4 on either side, one binary
    // operation with ldc.i4 first whose result is tested by brtrue or compared with a constant, and the first test of a
    // lowered switch, on the argument or on one binary operation of it.
    [Fact]
    public void EachTestWithAConstantIsFound()
    {
        var body = Body(Owner,
            Argument(0, 0), Constant(2, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            Constant(3, 0), Argument(0, 1), Row(CilOperation.BranchIfLessThanSigned, 2, new CilOperand.BranchTarget(7)),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.BitwiseAnd, 2), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(11)),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.Subtract, 2), Constant(2, 1),
            Row(CilOperation.BranchIfNotEqual, 2, new CilOperand.BranchTarget(16)),
            Argument(0, 0), Constant(4, 1), Row(CilOperation.ShiftLeft, 2), Constant(16, 1), Row(CilOperation.CompareGreaterThanSigned, 2),
            Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));
        var switches = Body(Owner,
            Argument(0, 0),
            Row(CilOperation.Duplicate, 1), Constant(0, 2), Row(CilOperation.BranchIfNotEqual, 3, new CilOperand.BranchTarget(6)),
            Row(CilOperation.Pop, 1), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(12)),
            Row(CilOperation.Duplicate, 1), Constant(1, 2), Row(CilOperation.BranchIfNotEqual, 3, new CilOperand.BranchTarget(11)),
            Row(CilOperation.Pop, 1), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(12)),
            Row(CilOperation.Pop, 1),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.Subtract, 2),
            Row(CilOperation.Duplicate, 1), Constant(0, 2), Row(CilOperation.BranchIfNotEqual, 3, new CilOperand.BranchTarget(20)),
            Row(CilOperation.Pop, 1), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(21)),
            Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        Assert.Equal(
            [
                new(KnownArgumentUseKind.ConstantTest, 0, 2),
                new(KnownArgumentUseKind.ConstantTest, 5, 6),
                new(KnownArgumentUseKind.ConstantTest, 7, 9),
                new(KnownArgumentUseKind.ConstantTest, 11, 13),
                new(KnownArgumentUseKind.ConstantTest, 16, 18),
            ],
            Find(body, 0));
        Assert.Equal([new(KnownArgumentUseKind.ConstantTest, 0, 1), new(KnownArgumentUseKind.ConstantTest, 12, 14)], Find(switches, 0));
    }

    // One binary operation with a constant whose result a branch tests decides on the value, whichever operation it is.
    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Subtract)]
    [InlineData(CilOperation.Multiply)]
    [InlineData(CilOperation.BitwiseAnd)]
    [InlineData(CilOperation.BitwiseOr)]
    [InlineData(CilOperation.BitwiseXor)]
    [InlineData(CilOperation.ShiftLeft)]
    [InlineData(CilOperation.ShiftRightSigned)]
    [InlineData(CilOperation.ShiftRightUnsigned)]
    public void EachBinaryOperationWithAConstantThatABranchTestsIsAUse(CilOperation operation)
    {
        var body = Body(Owner,
            Argument(0, 0), Constant(1, 1), Row(operation, 2), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
            Row(CilOperation.Return, 0));

        Assert.Equal([new(KnownArgumentUseKind.ConstantTest, 0, 2)], Find(body, 0));
    }

    // A binary operation with something other than a constant, or whose result is not tested, or is compared with
    // something other than a constant, or goes through a second operation; and a dup heading no switch. Then a result
    // two instructions read, on two paths: a test on one and a pop on the other.
    [Fact]
    public void ConstantShapesThatDecideNothingAreNoUses()
    {
        var body = Body(Owner,
            Argument(0, 0), Argument(1, 1), Row(CilOperation.BitwiseAnd, 2), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.Add, 2), Row(CilOperation.Pop, 1),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.Add, 2), Argument(1, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            Argument(0, 0), Constant(1, 1), Row(CilOperation.Add, 2), Constant(2, 1), Row(CilOperation.Add, 2),
            Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(20)),
            Argument(0, 0), Row(CilOperation.Duplicate, 1), Constant(0, 2), Row(CilOperation.BranchIfNotEqual, 3, new CilOperand.BranchTarget(25)),
            Row(CilOperation.Nop, 1), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));
        var twoReaders = Body(Owner,
            Argument(0, 0), Constant(1, 1), Row(CilOperation.Add, 2), Argument(1, 1),
            Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(7)),
            Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(8)), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(8)),
            Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        Assert.Empty(Find(body, 0));
        Assert.Empty(Find(twoReaders, 0));
    }

    [Fact]
    public void LoadsReadOtherwiseAreNoUses()
    {
        var body = Body(Owner,
            // cgt.un with the argument second never answers "not null".
            Row(CilOperation.LoadNull, 0), Argument(0, 1), Row(CilOperation.CompareGreaterThanUnsigned, 2), Row(CilOperation.Pop, 1),
            // A comparison with something other than null.
            Argument(0, 0), Argument(1, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            // Read by a dup, and by a store.
            Argument(0, 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.Pop, 2), Row(CilOperation.Pop, 1),
            Argument(0, 0), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            // An argument of a virtual call other than its receiver.
            Row(CilOperation.LoadNull, 0), Argument(0, 1), Calls(CilOperation.CallVirtual, Method("Virtual", 5, 1, isStatic: false,
                facts: static definition => definition with { IsVirtual = true }), 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        Assert.Empty(Find(body, 0));
    }

    [Fact]
    public void ValuesFromBothSidesOfAJoinAreNoUses()
    {
        // The argument (or the null beside it) is pushed on two paths that meet before the comparison.
        var body = Body(Owner,
            Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(4)),
            Argument(0, 0), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(5)),
            Argument(0, 0),
            Row(CilOperation.BranchIfFalse, 1, new CilOperand.BranchTarget(6)),
            Argument(0, 0), Argument(1, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(11)),
            Row(CilOperation.LoadNull, 1), Row(CilOperation.Branch, 2, new CilOperand.BranchTarget(12)),
            Row(CilOperation.LoadNull, 1),
            Row(CilOperation.CompareEqual, 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));

        Assert.Empty(Find(body, 0));
    }

    // The null reaches the comparison on one path and a pop on the other: removing it for the comparison would leave the
    // pop reading another value.
    [Fact]
    public void ANullAnotherPathAlsoReadsIsNoUse()
    {
        var body = Body(Owner,
            Row(CilOperation.LoadNull, 0), Argument(1, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(6)),
            Argument(0, 1), Row(CilOperation.CompareEqual, 2), Row(CilOperation.Branch, 1, new CilOperand.BranchTarget(7)),
            Row(CilOperation.Nop, 1),
            Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

        Assert.Empty(Find(body, 0));
    }

    [Fact]
    public void AReaderNoPathReachesIsNoUse()
    {
        var body = Body(Owner, Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)), Row(CilOperation.Return, 0));
        var graph = Graphs().Build(body);
        var origins = Origins().Analyze(new Validator().Validate(graph));
        var unreached = new Validator { Unreached = { 1 } }.Validate(graph);

        Assert.Empty(new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader()).Find(body, unreached, origins, 0));
    }

    [Fact]
    public void ACallTheFinderCannotResolveOrThatReadsTheValueBelowItsArgumentsIsNoUse()
    {
        // The heights say the first call reads two values, but its method takes one: no argument holds the load. Valid IL
        // never does this; the finder still answers no use rather than a wrong position.
        var body = Body(Owner,
            Argument(0, 0), Row(CilOperation.LoadNull, 1), Calls(CilOperation.Call, Method("One", 6, 1), 2), Row(CilOperation.Nop, 0),
            Argument(0, 0), Calls(CilOperation.Call, Method("Hidden", 7, 1), 1), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0));
        var (validated, origins) = Analyze(body);
        var finder = new KnownArgumentUseFinder(new Unresolved(5), new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader());

        Assert.Empty(finder.Find(body, validated, origins, 0));
    }

    // A taken address declines the argument; a store leaves which value each use reads to the reader, so the uses stay.
    [Theory]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AnArgumentTheBodyAddressesHasNoUsesAtAll(CilOperation operation)
    {
        var body = Body(Owner,
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(2)),
            Row(operation == CilOperation.StoreArgument ? CilOperation.LoadNull : CilOperation.Nop, 0),
            Row(operation, operation == CilOperation.StoreArgument ? 1 : 0, new CilOperand.Index(0)),
            Row(operation == CilOperation.StoreArgument ? CilOperation.Nop : CilOperation.Pop, operation == CilOperation.StoreArgument ? 0 : 1),
            Row(CilOperation.Return, 0));

        Assert.Equal(operation == CilOperation.LoadArgumentAddress, Find(body, 0).IsDefault);
        Assert.False(Find(body, 1).IsDefault);
        if (operation == CilOperation.StoreArgument)
        {
            Assert.Equal(KnownArgumentUseKind.NullTest, Assert.Single(Find(body, 0)).Kind);
        }
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var body = Body(Owner, Row(CilOperation.Return, 0));
        var (validated, origins) = Analyze(body);
        var finder = new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader());

        Assert.Throws<ArgumentNullException>(() => new KnownArgumentUseFinder(null!, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader()));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentUseFinder(Resolver.Instance, null!, new LoweredSwitchTestReader(), new TypeTestReader()));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), null!, new TypeTestReader()));
        Assert.Throws<ArgumentNullException>(() => new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, validated, origins, 0));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, null!, origins, 0));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, validated, null!, 0));
    }

    private static System.Collections.Immutable.ImmutableArray<KnownArgumentUse> Find(CilMethodBody body, int argument)
    {
        var (validated, origins) = Analyze(body);
        return new KnownArgumentUseFinder(Resolver.Instance, new BranchOperandCounter(), new LoweredSwitchTestReader(), new TypeTestReader()).Find(body, validated, origins, argument);
    }

    private sealed class Unresolved(int offset) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Offset == offset ? null : Resolver.Instance.Resolve(instruction);
    }
}
