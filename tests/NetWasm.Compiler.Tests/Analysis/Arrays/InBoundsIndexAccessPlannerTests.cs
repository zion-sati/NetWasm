// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The bounds proof of a marked index over in-memory bodies: an access is proven where its index is InBoundsIndex.Of for
// the very array it reads, and only there.
public sealed class InBoundsIndexAccessPlannerTests
{
    [Fact]
    public void ProvesAReadAWriteAndAnAddressAtAMarkedIndex()
    {
        var code = new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadInt32, 7).Op(CilOperation.StoreArrayElement, Element)
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElementAddress, Element).Op(CilOperation.Pop)
            .Return().Build();

        Assert.Equal([4, 11, 16], Plan(code));
    }

    public static TheoryData<string, ImmutableArray<CilInstruction>> Unproven() => new()
    {
        { "a mark of another array", new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "a store to the array between its loads", new CilBuilder()
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "an argument stored between its loads", new CilBuilder()
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.StoreArgument, 0)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "an array whose address the method takes", new CilBuilder()
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "an argument whose address the method takes", new CilBuilder()
            .Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "loads in two blocks", new CilBuilder()
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfTrue, "join").Label("join")
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "an array not loaded from a slot", new CilBuilder()
            .Local(CilOperation.LoadLocal, 3).Op(CilOperation.CastClass, new CilOperand.TypeIdentity(Ints)).Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "a mark's array not loaded from a slot", new CilBuilder()
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
            .Local(CilOperation.LoadLocal, 3).Op(CilOperation.CastClass, new CilOperand.TypeIdentity(Ints)).Op(CilOperation.Call, Marked)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "an index another call returns", new CilBuilder()
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Call, Other)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
        { "a mark whose result no access takes", new CilBuilder()
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Call, Marked)
            .Local(CilOperation.StoreLocal, 2).Return().Build() },
    };

    [Theory]
    [MemberData(nameof(Unproven))]
    public void ProvesNothingElse(string shape, ImmutableArray<CilInstruction> code) =>
        Assert.True(Plan(code).Length == 0, shape);

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => new InBoundsIndexAccessPlanner(null!, new Intrinsics(), new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new InBoundsIndexAccessPlanner(new StackValueOriginAnalysis(), null!, new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new InBoundsIndexAccessPlanner(new StackValueOriginAnalysis(), new Intrinsics(), null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
    }

    private static readonly CilOperand Marked = new CilOperand.MethodInstance(Mark);
    private static readonly CilOperand Other = new CilOperand.MethodInstance(Method(0x06000004, "Same", IntType, IntType));

    private static InBoundsIndexAccessPlanner Planner() => new(new StackValueOriginAnalysis(), new Intrinsics(), new AddressTakenVariableFinder());

    private static int[] Plan(ImmutableArray<CilInstruction> code) => [.. Planner().Plan(Validate(Body(code))).Order()];
}
