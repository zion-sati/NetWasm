// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ByRefStackTransferTests
{
    private static readonly AddressOrigin Bottom = AddressOrigin.Within(1);
    private static readonly AddressOrigin Middle = AddressOrigin.Within(2);
    private static readonly AddressOrigin Top = AddressOrigin.Within(3);
    private readonly Actors _actors = new();

    [Theory]
    [InlineData(CilOperation.Branch, 0)]
    [InlineData(CilOperation.BranchIfTrue, 1)]
    [InlineData(CilOperation.BranchIfFalse, 1)]
    [InlineData(CilOperation.BranchIfEqual, 2)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 2)]
    public void ABranchPopsItsOperands(CilOperation branch, int operands)
    {
        Assert.Equal(new[] { Bottom, Middle, Top }.Take(3 - operands), Transfer(Op(branch)));
        Assert.Empty(_actors.Calls);
    }

    [Fact]
    public void AnUnknownInstructionLosesTheStack()
    {
        _actors.Effect = null;

        Assert.Empty(Transfer(Op(CilOperation.Call)));
    }

    [Fact]
    public void ALoadPushesWhatTheSlotHolds()
    {
        Assert.Equal([Bottom, Middle, Top, Loaded(Local(5))], Transfer(Op(CilOperation.LoadLocal, 5), Native));
        Assert.Equal([Bottom, Middle, Top, Loaded(Argument(5))], Transfer(Op(CilOperation.LoadArgument, 5)));
        Assert.Equal(["load NativeInt", "load "], _actors.Calls);
    }

    [Fact]
    public void AStoreIsRecordedWithTheKindOnTop()
    {
        Transfer(Op(CilOperation.StoreLocal, 5));
        Transfer(Op(CilOperation.StoreArgument, 6));

        Assert.Equal([$"store {Local(5)} I8 3", $"store {Argument(6)} I8 3"], _actors.Calls);
    }

    [Fact]
    public void ADuplicateCopiesTheTop() => Assert.Equal([Bottom, Middle, Top, Top], Transfer(Op(CilOperation.Duplicate)));

    // An instruction's one result has a value; more have none.
    [Fact]
    public void AnyOtherInstructionPopsItsOperandsAndPushesItsResults()
    {
        _actors.Effect = (2, 1);
        Assert.Equal([Bottom, AddressOrigin.NonNull with { Value = LinearValue.Of(9) }], Transfer(Op(CilOperation.Add)));
        Assert.Equal(["origin 3", "value 3"], _actors.Calls);

        _actors.Effect = (3, 2);
        Assert.Equal([AddressOrigin.NonNull, AddressOrigin.NonNull], Transfer(Op(CilOperation.Add)));
        _actors.Effect = (1, 0);
        Assert.Equal([Bottom, Middle], Transfer(Op(CilOperation.Pop)));
    }

    [Fact]
    public void AnInstructionAndAStateAreRequired()
    {
        var transfer = new ByRefStackTransfer(_actors, _actors, _actors, _actors, _actors);

        Assert.Throws<ArgumentNullException>("instruction", () => transfer.Transfer(null!, [], null, 0, State(), Facts(), new()));
        Assert.Throws<ArgumentNullException>("state", () => transfer.Transfer(Constant(1), [], null, 0, null!, Facts(), new()));
    }

    private List<AddressOrigin> Transfer(CilInstruction instruction, CliValueKind? pushed = null)
    {
        var state = State(Bottom, Middle, Top);
        new ByRefStackTransfer(_actors, _actors, _actors, _actors, _actors)
            .Transfer(instruction, [Address, Native, Long], pushed, 3, state, Facts(), new());
        return state.Stack;
    }

    private sealed class Actors : IStackEffectResolver, ISlotLoadReader, ISlotStoreRecorder, IAddressOriginReader, ILinearResultReader
    {
        public (int Pops, int Pushes)? Effect { get; set; } = (0, 0);

        public List<string> Calls { get; } = [];

        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) => Effect;

        public AddressOrigin Read(Slot slot, CliValueKind? pushed, ByRefBlockState state, ByRefMethodFacts facts)
        {
            Calls.Add($"load {pushed}");
            return Loaded(slot);
        }

        public void Record(Slot slot, CliValueKind kind, int block, ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence) =>
            Calls.Add($"store {slot} {kind} {block}");

        public AddressOrigin Read(CilInstruction instruction, IReadOnlyList<AddressOrigin> origins, ByRefMethodFacts facts)
        {
            Calls.Add($"origin {origins.Count}");
            return AddressOrigin.NonNull;
        }

        public LinearValue? Read(CilInstruction instruction, ImmutableArray<CliValueKind> stack, IReadOnlyList<AddressOrigin> origins)
        {
            Calls.Add($"value {origins.Count}");
            return LinearValue.Of(9);
        }
    }
}
