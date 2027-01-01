// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// `array[(uint)x % (uint)array.Length]` over in-memory bodies: an int[] in argument 0 and in local 1, and x in local 0.
public sealed class RemainderIndexPlannerTests
{
    private static CilBuilder Index(CilBuilder code, CilOperation length = CilOperation.LoadArgument, int array = 0,
        CilOperation division = CilOperation.RemainderUnsigned) =>
        code.Local(CilOperation.LoadLocal, 0).Local(length, array).Op(CilOperation.LoadArrayLength).Op(CilOperation.ConvertInt32).Op(division);

    private static CilBuilder Read(CilBuilder code) => code.Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop);

    private static ImmutableHashSet<int> Plan(CilBuilder code) => Planner().Plan(Validate(Body(code.Return().Build())));

    private static RemainderIndexPlanner Planner() => new(
        new HeldSlotsReader(new StackValueOriginAnalysis(), new StoredSlotReader(new SlotAccessReader()), new AddressTakenVariableFinder()),
        new HeldSlotResolver());

    [Fact]
    public void ProvesAReadAWriteAndAnAddress()
    {
        var code = Read(Index(new CilBuilder().Local(CilOperation.LoadArgument, 0)));
        code = Index(code.Local(CilOperation.LoadLocal, 1), CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 7).Op(CilOperation.StoreArrayElement, Element);
        code = Index(code.Local(CilOperation.LoadArgument, 0)).Op(CilOperation.LoadArrayElementAddress, Element).Op(CilOperation.Pop);

        Assert.Equal([6, 15, 22], Plan(code).Order());
    }

    [Fact]
    public void AStoreBeforeBothLoadsOrAfterTheAccessChangesNothing()
    {
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 1);
        code = Read(Index(code, CilOperation.LoadLocal, 1)).Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1);

        Assert.Equal([8], Plan(code));
    }

    private static readonly MethodInstanceModel Count = Method(0x06000099, "Count", IntType, Ints);

    private static CilBuilder Array() => new CilBuilder().Local(CilOperation.LoadLocal, 1);

    private static readonly Dictionary<string, Func<CilBuilder>> Others = new()
    {
        ["the length of another array"] = () => Read(Index(Array())),
        ["a signed remainder"] = () => Read(Index(Array(), CilOperation.LoadLocal, 1, CilOperation.Remainder)),
        ["a quotient beside a remainder"] = () => Read(Index(Index(new CilBuilder(), CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 1), CilOperation.LoadLocal, 1, CilOperation.DivideUnsigned)),
        ["a sum with the remainder"] = () => Read(Index(Array(), CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)),
        ["a remainder of a number"] = () => Read(Array().Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 2).Op(CilOperation.RemainderUnsigned)),
        ["a remainder of another conversion"] = () => Read(Array().Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 2)
            .Op(CilOperation.ConvertInt32).Op(CilOperation.RemainderUnsigned)),
        ["a remainder of the length's low byte"] = () => Read(Array().Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadArrayLength)
            .Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(8, false, false, false, false)).Op(CilOperation.RemainderUnsigned)),
        ["a remainder of what a call counts in the array"] = () => Read(Array().Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Count)).Op(CilOperation.ConvertInt32).Op(CilOperation.RemainderUnsigned)),
        ["a remainder of the length and one"] = () => Read(Array().Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadArrayLength)
            .Op(CilOperation.ConvertInt32).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Op(CilOperation.RemainderUnsigned)),
        ["an array stored after its length was read"] = () => Read(Index(new CilBuilder(), CilOperation.LoadLocal, 1).Local(CilOperation.StoreLocal, 2)
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 2)),
        ["an array stored between its loads"] = () => Read(Index(Array().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1),
            CilOperation.LoadLocal, 1)),
        ["an array stored before the access"] = () => Read(Index(Array(), CilOperation.LoadLocal, 1).Local(CilOperation.LoadArgument, 0)
            .Local(CilOperation.StoreLocal, 1)),
        ["an array whose address the method takes"] = () => Read(Index(new CilBuilder().Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 1), CilOperation.LoadLocal, 1)),
        ["loads in two blocks"] = () => Read(Index(Array().Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfTrue, "join").Label("join"),
            CilOperation.LoadLocal, 1)),
        ["an array from no slot"] = () => Read(Index(new CilBuilder().Local(CilOperation.LoadLocal, 3).Op(CilOperation.CastClass, new CilOperand.TypeIdentity(Ints)),
            CilOperation.LoadLocal, 1)),
        ["no element access"] = () => Index(new CilBuilder()).Op(CilOperation.Pop),
        ["no remainder"] = () => Read(Array().Local(CilOperation.LoadLocal, 0)),
    };

    public static TheoryData<string> OtherNames() => [.. Others.Keys];

    [Theory]
    [MemberData(nameof(OtherNames))]
    public void ProvesNothingElse(string shape) => Assert.Empty(Plan(Others[shape]()));

    [Fact]
    public void TheEliminatorsPlannerAsksIt()
    {
        var body = Body(Read(Index(new CilBuilder().Local(CilOperation.LoadArgument, 0))).Return().Build());

        Assert.Equal([6], ArrayBoundsCheckEliminatorFactory.Planner(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new Intrinsics()).Plan(Validate(body)));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RemainderIndexPlanner(null!, new HeldSlotResolver()));
        Assert.Throws<ArgumentNullException>(() => new RemainderIndexPlanner(
            new HeldSlotsReader(new StackValueOriginAnalysis(), new StoredSlotReader(new SlotAccessReader()), new AddressTakenVariableFinder()), null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
    }
}
