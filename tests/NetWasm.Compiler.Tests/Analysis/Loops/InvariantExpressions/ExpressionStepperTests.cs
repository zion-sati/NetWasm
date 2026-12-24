// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions.ExpressionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class ExpressionStepperTests
{
    private static readonly MethodInstanceModel Root = Method("Math", "Sqrt", Real, [Real]);
    private static readonly MethodInstanceModel Discard = Method("Math", "Discard", CliTypeIdentity.Primitive("v", CliValueKind.Void), [Real]);

    // Each instruction's effect on the stack of a run; null where an expression cannot contain it.
    [Theory]
    [InlineData("nop", "", "")]
    [InlineData("ldc.i4", "", "i4")]
    [InlineData("ldc.i8", "", "i8")]
    [InlineData("ldc.r4", "", "f4")]
    [InlineData("ldc.r8", "", "f8")]
    [InlineData("ldloc 0", "", "i4")]
    [InlineData("ldloc 4", "", "v128")]
    [InlineData("ldloc 5", "", null)]
    [InlineData("ldloc 9", "", null)]
    [InlineData("ldarg 0", "", "i4")]
    [InlineData("ldarg 2", "", null)]
    [InlineData("ldarg 3", "", null)]
    [InlineData("stloc 0", "i4", "")]
    [InlineData("stloc 0", "", null)]
    [InlineData("stloc 9", "i4", null)]
    [InlineData("dup", "i4", "i4,i4")]
    [InlineData("dup", "", null)]
    [InlineData("pop", "i4", "")]
    [InlineData("pop", "", null)]
    [InlineData("add", "i4,i4", "i4")]
    [InlineData("sub", "f4,i4", "f4")]
    [InlineData("mul", "i4,f8", "f8")]
    [InlineData("and", "i4", null)]
    [InlineData("div", "f8,f8", "f8")]
    [InlineData("rem", "f4,f4", "f4")]
    [InlineData("div", "i4,i4", null)]
    [InlineData("div", "f8,i4", null)]
    [InlineData("div", "i4,f8", null)]
    [InlineData("shl", "i8,i4", "i8")]
    [InlineData("shr", "i4", null)]
    [InlineData("shr.un", "", null)]
    [InlineData("neg", "i4", "i4")]
    [InlineData("not", "", null)]
    [InlineData("ceq", "i4,i4", "i4")]
    [InlineData("clt", "f8,f8", "i4")]
    [InlineData("cgt", "i4", null)]
    [InlineData("conv.i4", "i8", "i4")]
    [InlineData("conv.u4", "", null)]
    [InlineData("conv.i8", "i4", "i8")]
    [InlineData("conv.r4", "i4", "f4")]
    [InlineData("conv.r8", "i4", "f8")]
    [InlineData("conv.r.un", "i4", "f8")]
    [InlineData("call", "f8", "f8")]
    [InlineData("call discard", "f8", "")]
    [InlineData("call", "", null)]
    [InlineData("call other", "f8", null)]
    [InlineData("throw", "", null)]
    public void AppliesAnInstructionToTheStack(string instruction, string before, string? after)
    {
        var walk = new ExpressionWalk { State = new(Kinds(before), []) };

        var applied = Apply(Instruction(instruction), walk, pureCall: instruction != "call other");

        Assert.Equal(after is not null, applied);
        if (after is not null) Assert.Equal(Kinds(after), walk.State.Stack);
    }

    // A local the loop writes is read only after the run wrote it; an argument it writes, not at all.
    [Fact]
    public void ReadsWhatTheLoopWritesOnlyAfterTheRunWroteIt()
    {
        (bool, int)[] written = [(false, 0), (true, 0)];
        var walk = new ExpressionWalk();

        Assert.False(Apply(I(CilOperation.LoadLocal, 0), walk, written: written));
        Assert.False(Apply(I(CilOperation.LoadArgument, 0), walk, written: written));
        walk.State.Stack.Add(CliValueKind.I4);
        Assert.True(Apply(I(CilOperation.StoreLocal, 0), walk, written: written));
        Assert.True(Apply(I(CilOperation.LoadLocal, 0), walk, written: written));
    }

    [Fact]
    public void ReadsAnInstanceMethodsParametersButNotItsInstance()
    {
        var walk = new ExpressionWalk();

        Assert.False(Apply(I(CilOperation.LoadArgument, 0), walk, instance: true));
        Assert.True(Apply(I(CilOperation.LoadArgument, 1), walk, instance: true));
        Assert.Equal([CliValueKind.I4], walk.State.Stack);
    }

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, 1)]
    [InlineData(CilOperation.BranchIfFalse, 1)]
    [InlineData(CilOperation.BranchIfEqual, 2)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 2)]
    public void KeepsTheStateAtAForwardBranchsTarget(CilOperation branch, int operands)
    {
        var walk = new ExpressionWalk { State = new([.. Enumerable.Repeat(CliValueKind.I4, operands)], []) };

        Assert.True(Apply(Jump(branch, 3), walk, target: 3));
        Assert.Equal((1, true), (walk.Branches, walk.Reachable));
        Assert.Empty(walk.Pending[3].Stack);
        Assert.Empty(walk.State.Stack);
        // Too few operands, or a branch that does not go ahead.
        Assert.False(Apply(Jump(branch, 3), walk, target: 3));
        walk.State.Stack.AddRange(Enumerable.Repeat(CliValueKind.I4, operands));
        Assert.False(Apply(Jump(branch, 0), walk, target: 0));
    }

    // Past an unconditional branch nothing falls through; states meeting at one target must hold the same stack.
    [Fact]
    public void MeetsTheStatesThatArriveAtOneTarget()
    {
        var walk = new ExpressionWalk { State = new([CliValueKind.I4], [1, 2]) };
        Assert.True(Apply(Jump(CilOperation.Branch, 3), walk, target: 3));
        Assert.Equal((1, false), (walk.Branches, walk.Reachable));

        walk.State = new([CliValueKind.I4], [2]);
        Assert.True(Apply(Jump(CilOperation.Branch, 3), walk, target: 3));
        Assert.Equal([2], walk.Pending[3].Assigned);

        walk.State = new([CliValueKind.F8], []);
        Assert.False(Apply(Jump(CilOperation.Branch, 3), walk, target: 3));
        walk.State = new([CliValueKind.F8, CliValueKind.I4], []);
        Assert.False(Apply(Jump(CilOperation.BranchIfTrue, 3), walk, target: 3));
        Assert.False(Apply(Jump(CilOperation.Branch, 0), walk, target: 0));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ExpressionStepper(null!, new Calls(true)));
        Assert.Throws<ArgumentNullException>(() => new ExpressionStepper(new Resolver(), null!));
    }

    // The instruction at index 1 of a body, its branch landing at `target`.
    private static bool Apply(
        CilInstruction instruction,
        ExpressionWalk walk,
        int target = -1,
        bool pureCall = true,
        bool instance = false,
        (bool, int)[]? written = null)
    {
        var body = Body(Numbered(I(CilOperation.Nop), instruction, I(CilOperation.Nop), I(CilOperation.Return)), instance);
        var scope = Scope(body, targets: [-1, target, -1, -1], written: written);
        return new ExpressionStepper(new Resolver(), new Calls(pureCall)).Apply(scope, 0, 1, walk);
    }

    private static CilInstruction Instruction(string name) => name.Split(' ') switch
    {
        ["ldloc", var index] => I(CilOperation.LoadLocal, int.Parse(index, System.Globalization.CultureInfo.InvariantCulture)),
        ["ldarg", var index] => I(CilOperation.LoadArgument, int.Parse(index, System.Globalization.CultureInfo.InvariantCulture)),
        ["stloc", var index] => I(CilOperation.StoreLocal, int.Parse(index, System.Globalization.CultureInfo.InvariantCulture)),
        ["call", "discard"] => Call(Discard),
        ["call", ..] => Call(Root),
        _ => I(name switch
        {
            "nop" => CilOperation.Nop,
            "ldc.i4" => CilOperation.LoadInt32,
            "ldc.i8" => CilOperation.LoadInt64,
            "ldc.r4" => CilOperation.LoadFloat32,
            "ldc.r8" => CilOperation.LoadFloat64,
            "dup" => CilOperation.Duplicate,
            "pop" => CilOperation.Pop,
            "add" => CilOperation.Add,
            "sub" => CilOperation.Subtract,
            "mul" => CilOperation.Multiply,
            "and" => CilOperation.BitwiseAnd,
            "div" => CilOperation.Divide,
            "rem" => CilOperation.Remainder,
            "shl" => CilOperation.ShiftLeft,
            "shr" => CilOperation.ShiftRightSigned,
            "shr.un" => CilOperation.ShiftRightUnsigned,
            "neg" => CilOperation.Negate,
            "not" => CilOperation.OnesComplement,
            "ceq" => CilOperation.CompareEqual,
            "clt" => CilOperation.CompareLessThanSigned,
            "cgt" => CilOperation.CompareGreaterThanSigned,
            "conv.i4" => CilOperation.ConvertInt32,
            "conv.u4" => CilOperation.ConvertInt32Unsigned,
            "conv.i8" => CilOperation.ConvertInt64,
            "conv.r4" => CilOperation.ConvertFloat32,
            "conv.r8" => CilOperation.ConvertFloat64,
            "conv.r.un" => CilOperation.ConvertFloatUnsigned,
            _ => CilOperation.Throw,
        }),
    };

    private static List<CliValueKind> Kinds(string kinds) =>
        [.. kinds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(static kind => Enum.Parse<CliValueKind>(kind, ignoreCase: true))];

    private sealed class Resolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private sealed class Calls(bool invariant) : IInvariantCallClassifier
    {
        public bool IsInvariant(ImmutableArray<CilInstruction> instructions, int first, int index, MethodInstanceModel method) => invariant;
    }
}
