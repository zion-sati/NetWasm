// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// What an instruction does to the values followed on the stack and in locals (Y young, N null, O another value).
public sealed class YoungInstructionFollowerTests
{
    private readonly Synchronizer _synchronizer = new(result: false);

    [Theory]
    [InlineData(true, "Y")]
    [InlineData(false, "O")]
    public void ALoadOfALocalGivesYoungOnlyWhereTheLocalIsFollowedAsYoung(bool young, string pushed)
    {
        var (result, stack, locals) = Follow(CilOperation.LoadLocal, Idx(2), "", young ? [2] : [], next: Depth(1));

        Assert.True(result);
        Assert.Equal(pushed, stack);
        Assert.Equal(young ? [2] : [], locals);
    }

    [Fact]
    public void ALoadOfNullGivesNull() => Assert.Equal("N", Follow(CilOperation.LoadNull, None, "", [], next: Depth(1)).Stack);

    // A young value stored to a local the method does not take the address of is followed there; any other store forgets it.
    [Theory]
    [InlineData("Y", false, true)]
    [InlineData("Y", true, false)]
    [InlineData("O", false, false)]
    [InlineData("N", false, false)]
    public void AStoreToALocalFollowsAYoungValueUnlessItsAddressIsTaken(string stored, bool exposed, bool followed)
    {
        var (result, stack, locals) = Follow(CilOperation.StoreLocal, Idx(2), "O" + stored, followed ? [] : [2], exposed ? [2] : [], Depth(1));

        Assert.True(result);
        Assert.Equal("O", stack);
        Assert.Equal(followed ? [2] : [], locals);
    }

    [Theory]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.Duplicate)]
    [InlineData(CilOperation.NewArray)]
    public void AnInstructionThatNeedsAValueTheStackLacksSynchronizesWithTheNextStack(CilOperation operation)
    {
        var (result, _, _) = Follow(operation, Idx(0), "", [], next: Depth(2));

        Assert.False(result);
        Assert.Equal(1, _synchronizer.Calls);
    }

    [Fact]
    public void ADuplicateCarriesTheTopValue() => Assert.Equal("OYY", Follow(CilOperation.Duplicate, None, "OY", [], next: Depth(3)).Stack);

    [Fact]
    public void ANewArrayGivesAYoungObject() => Assert.Equal("OY", Follow(CilOperation.NewArray, None, "OO", [], next: Depth(2)).Stack);

    // A newobj pops its constructor's arguments, as many as the next stack leaves, and gives a young object when the
    // constructor cannot collect and the next stack holds a reference there.
    [Theory]
    [InlineData(false, true, "OY")]
    [InlineData(true, true, "OO")]
    [InlineData(false, false, "OO")]
    public void ANewObjectGivesAYoungObjectWhenItsConstructorCannotCollect(bool collects, bool reference, string expected)
    {
        var map = Safepoint(3, collects);

        var (result, stack, _) = Follow(CilOperation.NewObject, None, "OY", [], map: map, next: Depth(2, reference ? Reference : Integer));

        Assert.True(result);
        Assert.Equal(expected, stack);
    }

    [Fact]
    public void ANewObjectAtASafepointItHasNoMapForGivesAnOtherValue() =>
        Assert.Equal("OO", Follow(CilOperation.NewObject, None, "OY", [], next: Depth(2)).Stack);

    [Fact]
    public void ANewObjectPopsHowManyTheNextStackLeaves() =>
        Assert.Equal("OY", Follow(CilOperation.NewObject, None, "OOY", [], map: Safepoint(3), next: Depth(2)).Stack);

    [Fact]
    public void ANewObjectAtTheEndOfTheBlockCannotBeFollowed()
    {
        Assert.False(Follow(CilOperation.NewObject, None, "O", [], next: default).Result);
        Assert.Equal(0, _synchronizer.Calls);
    }

    [Theory]
    [InlineData("", 2)]
    [InlineData("O", 0)]
    public void ANewObjectWhoseNextStackIsBeyondTheFollowedOneSynchronizes(string stack, int nextDepth)
    {
        Assert.False(Follow(CilOperation.NewObject, None, stack, [], next: Depth(nextDepth)).Result);
        Assert.Equal(1, _synchronizer.Calls);
    }

    [Fact]
    public void AnyOtherInstructionPopsAndPushesOtherValues() =>
        Assert.Equal("O", Follow(CilOperation.Add, None, "YY", [], next: Depth(1)).Stack);

    [Fact]
    public void AnyOtherInstructionWhoseEffectOnlyItsMethodDecidesSynchronizes()
    {
        Assert.False(Follow(CilOperation.Call, Idx(0), "YY", [], next: Depth(1)).Result);
        Assert.Equal(1, _synchronizer.Calls);
    }

    [Fact]
    public void AnyOtherInstructionThatNeedsMoreThanTheStackHoldsSynchronizes()
    {
        Assert.False(Follow(CilOperation.Add, None, "Y", [], next: Depth(1)).Result);
        Assert.Equal(1, _synchronizer.Calls);
    }

    [Fact]
    public void AtTheEndOfTheBlockWhateverIsFollowedIsKept()
    {
        var (result, stack, _) = Follow(CilOperation.Nop, None, "YO", [], next: default);

        Assert.True(result);
        Assert.Equal("YO", stack);
        Assert.Equal(0, _synchronizer.Calls);
    }

    [Fact]
    public void ADepthTheNextStackDisagreesWithSynchronizesAndTakesItsResult()
    {
        Assert.False(Follow(CilOperation.Nop, None, "YO", [], next: Depth(3)).Result);
        Assert.Equal(1, _synchronizer.Calls);

        var agreeing = new Synchronizer(result: true);
        Assert.True(new YoungInstructionFollower(agreeing).Follow(Instruction(CilOperation.Nop), Stack("YO"), [], new HashSet<int>(), null, Depth(3)));
    }

    [Fact]
    public void AgreeingDepthsNeedNoSynchronizing()
    {
        Assert.True(Follow(CilOperation.Nop, None, "YO", [], next: Depth(2)).Result);
        Assert.Equal(0, _synchronizer.Calls);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var follower = new YoungInstructionFollower(_synchronizer);
        var instruction = Instruction(CilOperation.Nop);

        Assert.Throws<ArgumentNullException>(() => new YoungInstructionFollower(null!));
        Assert.Throws<ArgumentNullException>(() => follower.Follow(null!, [], [], new HashSet<int>(), null, Depth(1)));
        Assert.Throws<ArgumentNullException>(() => follower.Follow(instruction, null!, [], new HashSet<int>(), null, Depth(1)));
        Assert.Throws<ArgumentNullException>(() => follower.Follow(instruction, [], null!, new HashSet<int>(), null, Depth(1)));
        Assert.Throws<ArgumentNullException>(() => follower.Follow(instruction, [], [], null!, null, Depth(1)));
    }

    private (bool Result, string Stack, int[] Locals) Follow(
        CilOperation operation,
        CilOperand operand,
        string stack,
        int[] youngLocals,
        int[]? exposed = null,
        ImmutableArray<CliValueKind> next = default,
        SafepointRootMap? map = null)
    {
        var values = Stack(stack);
        var locals = youngLocals.ToHashSet();
        var result = new YoungInstructionFollower(_synchronizer)
            .Follow(Instruction(operation, operand), values, locals, (exposed ?? []).ToHashSet(), map, next);
        return (result, Letters(values), [.. locals.Order()]);
    }

    private sealed class Synchronizer(bool result) : IYoungStackSynchronizer
    {
        public int Calls { get; private set; }

        public bool Synchronize(List<YoungValue> stack, ImmutableArray<CliValueKind> next)
        {
            Calls++;
            return result;
        }
    }
}
