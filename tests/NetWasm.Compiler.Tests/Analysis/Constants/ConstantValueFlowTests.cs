// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ConstantValueFlowTests
{
    // An inlined callee's argument, pushed before the bounds checks of the arguments after it, is stored to the
    // callee's parameter local in a later block: its loads still read the null.
    [Fact]
    public void AStackNullStoredInALaterBlockReachesItsLoads()
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Instruction(3, CilOperation.Nop),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(6, CilOperation.Return));

        Assert.True(Solve(body).TryGetValue(5, out var value));
        Assert.Equal(KnownConstant.Null, value);
    }

    // A join keeps what every path agrees on: the same int32 from both, nothing when they differ or one stores an
    // unknown value.
    [Theory]
    [InlineData(7, 7, true)]
    [InlineData(7, 8, false)]
    [InlineData(7, null, false)]
    public void AJoinKnowsWhatEveryPathStored(int left, int? right, bool known)
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(left)),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            right is { } value
                ? Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(value))
                : Instruction(5, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(6, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(8, CilOperation.Return));

        Assert.Equal(known, Solve(body).TryGetValue(7, out var loaded));
        if (known) Assert.Equal(KnownConstant.Int32(left), loaded);
    }

    // A call cannot write a local whose address is never taken; one whose address is taken is not followed at all.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ALocalOutlivesACallUnlessItsAddressIsTaken(bool addressTaken, bool known)
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadNull),
            Instruction(3, CilOperation.LoadNull),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(Method())),
            Instruction(5, CilOperation.Pop),
            addressTaken
                ? Instruction(6, CilOperation.LoadLocalAddress, new CilOperand.Index(0))
                : Instruction(6, CilOperation.LoadNull),
            Instruction(7, CilOperation.Pop),
            Instruction(8, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(9, CilOperation.Return));

        Assert.Equal(known, Solve(body).TryGetValue(8, out _));
    }

    // An instruction whose stack effect is unknown forgets the stack, so what it leaves is not stored as a constant;
    // the locals are kept.
    [Fact]
    public void AnUnknownStackEffectForgetsTheStackButNotTheLocals()
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadNull),
            Instruction(3, CilOperation.CallIndirect),
            Instruction(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.Pop),
            Instruction(6, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(8, CilOperation.Return));

        var facts = Solve(body);

        Assert.True(facts.TryGetValue(4, out var kept));
        Assert.Equal(KnownConstant.Null, kept);
        Assert.False(facts.TryGetValue(7, out _));
    }

    // An instruction whose stack effect is unknown forgets only the values it may take: a constant pushed after it, as
    // after a stackalloc, is stored as one, and a store in a later block still reads it from the stack.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AConstantPushedAfterAnUnknownStackEffectIsKept(bool storedInALaterBlock)
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.CallIndirect),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(6)),
            storedInALaterBlock
                ? Instruction(3, CilOperation.Nop)
                : Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)),
            Instruction(6, CilOperation.Nop),
            storedInALaterBlock
                ? Instruction(7, CilOperation.StoreLocal, new CilOperand.Index(1))
                : Instruction(7, CilOperation.Nop),
            Instruction(8, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(9, CilOperation.Pop),
            Instruction(10, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(11, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(12, CilOperation.Return));

        var facts = Solve(body);

        Assert.True(facts.TryGetValue(8, out var stored));
        Assert.Equal(KnownConstant.Int32(6), stored);
        // The value under it is the one the unknown instruction left.
        Assert.False(facts.TryGetValue(11, out _));
    }

    // Where paths meet, the values each knows line up from the top: one path's stack known whole and another's known
    // only above what an unknown instruction left still agree on the value on top, and differing values agree on none.
    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void PathsMeetOnTheValuesKnownAtTheTopOfTheStack(int pushedAfterTheUnknown, bool known)
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(8)),
            Instruction(5, CilOperation.CallIndirect),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(pushedAfterTheUnknown)),
            Instruction(7, CilOperation.Nop),
            Instruction(8, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(9, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(10, CilOperation.Pop),
            Instruction(11, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(12, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(13, CilOperation.Return));

        var facts = Solve(body);

        Assert.Equal(known, facts.TryGetValue(9, out var top));
        if (known) Assert.Equal(KnownConstant.Int32(7), top);
        Assert.False(facts.TryGetValue(12, out _));
    }

    // A catch handler starts with what was thrown, which is unknown, under the values it pushes itself: its own
    // constants are known, and the exception it stores is not, so the join after the try keeps neither store.
    [Fact]
    public void AHandlersOwnConstantsAreKnown()
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(5, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(6, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(7, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(8, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            Instruction(9, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(10, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 3, 6, new EntityKey(ValidationTestData.Assembly, 0x02000002), null)],
        };

        var facts = Solve(body);

        Assert.True(facts.TryGetValue(5, out var stored));
        Assert.Equal(KnownConstant.Int32(5), stored);
        Assert.False(facts.TryGetValue(9, out _));
    }

    // A handler can start after any instruction of its try block, so it knows nothing; what a finally stores reaches
    // the code after it, which keeps only what both agree on.
    [Fact]
    public void AHandlerStartsKnowingNothingAndAFinallysStoreReachesTheCodeAfterIt()
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(6, CilOperation.EndFinally),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(8, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 3, 3, 4, null, null)],
        };

        var facts = Solve(body);

        Assert.False(facts.TryGetValue(3, out _));
        Assert.False(facts.TryGetValue(7, out _));
    }

    // The catch handler a filter leads to has no edge from endfilter in the graph: it still starts knowing nothing, and
    // what it stores reaches the join after the try (as a Debug build's return value does), which keeps neither value.
    [Fact]
    public void AFiltersHandlerStoreReachesTheJoinAfterTheTry()
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(6)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(2, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            Instruction(3, CilOperation.Pop),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(5, CilOperation.EndFilter),
            Instruction(6, CilOperation.Pop),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(100)),
            Instruction(8, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            Instruction(10, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(11, CilOperation.Return)) with
        {
            ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 3, 6, 4, null, 3)],
        };

        Assert.False(Solve(body).TryGetValue(10, out _));
    }

    // A null stored to an int32 local, or an int32 to a reference local, is not a constant of that local.
    [Fact]
    public void FollowsOnlyInt32AndReferenceLocalsWithTheirOwnKindOfConstant()
    {
        var body = new CilMethodBody(Method().Definition, 4, [CliValueKind.I4, CliValueKind.I8], [
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(6, CilOperation.Return)]);

        var facts = Solve(body);

        Assert.False(facts.TryGetValue(4, out _));
        Assert.False(facts.TryGetValue(5, out _));
    }

    [Fact]
    public void RejectsMissingResolverAndGraph()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstantValueFlow(null!, UnreadStaticArrayLengths.Instance));
        Assert.Throws<ArgumentNullException>(() => new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), null!));
        Assert.Throws<ArgumentNullException>(() => Flow().Solve(null!));
    }

    // A method of N loops, each counting with a local of its own, as Roslyn gives each loop's counter: every counter
    // crosses blocks. The analysis allocates in proportion to the loops, where an array of every counter at every
    // block took them squared (206 MB at 1,000 loops, 820 MB at 2,000; 8,000 such loops in handlers held gigabytes).
    [Fact]
    public void ManyLoopsWithCountersOfTheirOwnAllocateInProportionToThem()
    {
        // Both past 1,024 counters, so the trie has the same depth for each.
        var small = Allocated(2_000);
        var large = Allocated(4_000);

        Assert.True(large < small * 3, $"2,000 loops: {small} bytes; 4,000: {large}");
    }

    private static long Allocated(int loops)
    {
        var instructions = new List<CilInstruction>();
        for (var loop = 0; loop < loops; loop++)
        {
            var start = loop * 10;
            var counter = new CilOperand.Index(loop);
            instructions.AddRange(
                Instruction(start, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
                Instruction(start + 1, CilOperation.StoreLocal, counter),
                Instruction(start + 2, CilOperation.Branch, new CilOperand.BranchTarget(start + 7)),
                Instruction(start + 3, CilOperation.LoadLocal, counter),
                Instruction(start + 4, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                Instruction(start + 5, CilOperation.Add),
                Instruction(start + 6, CilOperation.StoreLocal, counter),
                Instruction(start + 7, CilOperation.LoadLocal, counter),
                Instruction(start + 8, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(start + 9, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(start + 3)));
        }
        instructions.Add(Instruction(loops * 10, CilOperation.Return));
        var body = new CilMethodBody(Method().Definition, 4, [.. Enumerable.Repeat(CliValueKind.I4, loops)], [.. instructions]);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var flow = Flow();
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = flow.Solve(graph);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // An array allocated with a constant length is known by its length, through a reference local, so its ldlen is that
    // int32 (converted or not), as an inlined array enumerator's bound is the length of `new T[0]`. An unknown length, or
    // an int32 local given the array, knows nothing.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AnArrayOfAKnownLengthGivesItsLengthToLdlen(bool constantLength, bool known)
    {
        var body = Locals(
            constantLength
                ? Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))
                : Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4))),
            Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.LoadArrayLength),
            Instruction(5, CilOperation.ConvertInt32),
            Instruction(6, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(8, CilOperation.Return));

        var facts = Solve(body);

        Assert.Equal(known, facts.TryGetValue(3, out var array) && array == KnownConstant.ArrayOfLength(0));
        Assert.Equal(known, facts.TryGetValue(7, out var length) && length == KnownConstant.Int32(0));
    }

    // A literal stored to a reference local is a reference that is not null, and no int32; stored to an int32 local it is
    // no constant of that local.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void ALiteralIsANonNullReferenceOfAReferenceLocal(int local, bool known)
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadString, new CilOperand.UserString("lit")),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(local)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(local)),
            Instruction(3, CilOperation.Return));

        Assert.Equal(known, Solve(body).TryGetValue(2, out var loaded));
        if (known)
        {
            Assert.Equal(KnownConstant.NonNull, loaded);
            Assert.True(loaded.IsNonNull);
            Assert.False(loaded.IsInt32);
        }
    }

    // An argument a starg writes is followed as a local is, across blocks, unless its address is taken.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AStoredArgumentIsFollowedUnlessItsAddressIsTaken(bool addressTaken, bool known)
    {
        var body = Locals(
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreArgument, new CilOperand.Index(1)),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            addressTaken
                ? Instruction(4, CilOperation.LoadArgumentAddress, new CilOperand.Index(1))
                : Instruction(4, CilOperation.LoadNull),
            Instruction(5, CilOperation.Pop),
            Instruction(6, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(7, CilOperation.Return));

        Assert.Equal(known, Solve(body).TryGetValue(6, out var value));
        Assert.Equal(known ? KnownConstant.Null : default, value);
    }

    // An instance method's `this` is not followed and its parameters are numbered after it; an int32 parameter holds an
    // int32.
    [Fact]
    public void AnInstanceMethodsParametersComeAfterItsThis()
    {
        var definition = Method().Definition with
        {
            IsStatic = false,
            Signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4),
        };
        var body = new CilMethodBody(definition, 4, [CliValueKind.I4], [
            Instruction(0, CilOperation.LoadNull),
            Instruction(1, CilOperation.StoreArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            Instruction(3, CilOperation.StoreArgument, new CilOperand.Index(1)),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.Pop),
            Instruction(6, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(7, CilOperation.Return)]);

        var facts = Solve(body);

        Assert.False(facts.TryGetValue(4, out _));
        Assert.True(facts.TryGetValue(6, out var value));
        Assert.Equal(KnownConstant.Int32(5), value);
    }

    // A method with no int32 or reference local or parameter follows nothing.
    [Fact]
    public void AMethodWithNothingToFollowKnowsNothing()
    {
        var definition = Method().Definition with { Signature = MethodSignatureModel.Create(CliValueKind.I4) };
        var body = new CilMethodBody(definition, 4, [CliValueKind.I8], [
            Instruction(0, CilOperation.LoadInt64, new CilOperand.ConstantI8(1)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(3, CilOperation.Return)]);

        Assert.False(Solve(body).TryGetValue(2, out _));
    }

    private static CilMethodBody Locals(params CilInstruction[] instructions) =>
        new(Method().Definition, 4, [CliValueKind.ManagedReference, CliValueKind.I4], [.. instructions]);

    private static ConstantValueFacts Solve(CilMethodBody body) =>
        Flow().Solve(new ControlFlowGraphBuilderFactory().Create().Build(body));
}
