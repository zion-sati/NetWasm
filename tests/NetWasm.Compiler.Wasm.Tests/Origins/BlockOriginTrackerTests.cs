// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Tests.ScalarPromotion;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using static NetWasm.Compiler.Wasm.Tests.ScalarPromotion.PromotionFixture;

namespace NetWasm.Compiler.Wasm.Tests.Origins;

public sealed class BlockOriginTrackerTests
{
    private sealed class FakeCalls(bool handled) : IDirectCallEffectApplier
    {
        public List<string> Seen { get; } = [];

        public bool Apply(AddressOriginScan scan, AddressTakenPromotionRequest request, CilInstruction instruction, List<ImmutableHashSet<int>> origins)
        {
            Seen.Add(string.Join(",", origins.Select(static origin => "{" + string.Join(" ", origin.Order()) + "}")));
            if (handled) origins.Clear();
            return handled;
        }
    }

    private sealed class FakeProduced(Func<CilOperation, int> count) : IProducedValueCounter
    {
        public int Count(CilInstruction instruction) => count(instruction.Operation);
    }

    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    private static AddressOriginScan Scan(params int[] promoted) =>
        new(promoted.ToDictionary(static local => local, static _ => Int32));

    private static AddressOriginScan Track(PromotionFixture fixture, StructuredMethod method, AddressOriginScan scan, FakeCalls calls, Func<CilOperation, int>? produced = null)
    {
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var request = fixture.Request(method, target, ManagedByRefMethodEffects.Empty);
        new BlockOriginTracker(calls, new UnprojectedFieldOriginApplier(),
            new UnmodeledInstructionApplier(new FakeProduced(produced ?? (static _ => 1)))).Track(scan, request, method.Blocks[method.EntryBlock]);
        return scan;
    }

    [Fact]
    public void AnAddressAKnownCallTakesStaysPromotable()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress));
        var calls = new FakeCalls(handled: true);

        var scan = Track(fixture, method, Scan(0), calls);

        Assert.Equal(["{0}"], calls.Seen);
        Assert.Empty(scan.Rejected);
    }

    [Fact]
    public void AnAddressACallCannotBeAnalyzedForIsRejected()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress));

        var scan = Track(fixture, method, Scan(0), new FakeCalls(handled: false));

        Assert.Equal([0], scan.Rejected);
    }

    [Fact]
    public void TheAddressOfALocalNotPromotableIsNotFollowed()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32, fixture.Int32],
            Step(LocalAddress(0, 1)),
            Step(Instruction(1, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress));
        var calls = new FakeCalls(handled: true);

        var scan = Track(fixture, method, Scan(0), calls);

        Assert.Equal(["{}"], calls.Seen);
        Assert.Empty(scan.Rejected);
    }

    [Fact]
    public void ADuplicatedAddressIsTwoValuesOfTheStack()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Duplicate), CliValueKind.ManagedAddress),
            Step(Instruction(2, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress, CliValueKind.ManagedAddress));
        var calls = new FakeCalls(handled: true);

        Track(fixture, method, Scan(0), calls);

        Assert.Equal(["{0},{0}"], calls.Seen);
    }

    [Fact]
    public void AnInstructionThatConsumesAnAddressRejectsItsLocal()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Pop), CliValueKind.ManagedAddress),
            Step(Instruction(2, CilOperation.Nop)));

        var scan = Track(fixture, method, Scan(0), new FakeCalls(handled: true), static _ => 0);

        Assert.Equal([0], scan.Rejected);
    }

    [Fact]
    public void AnInstructionThatLeavesAnAddressBelowItLeavesItsLocalPromotable()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), CliValueKind.ManagedAddress),
            Step(Instruction(2, CilOperation.Pop), CliValueKind.ManagedAddress, CliValueKind.I4),
            Step(Instruction(3, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress));
        var calls = new FakeCalls(handled: true);

        var scan = Track(fixture, method, Scan(0), calls, static operation => operation == CilOperation.Pop ? 0 : 1);

        Assert.Empty(scan.Rejected);
    }

    [Fact]
    public void ValuesAnInstructionPushesHoldNoAddress()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), CliValueKind.ManagedAddress),
            Step(Instruction(2, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress, CliValueKind.I4));
        var calls = new FakeCalls(handled: true);

        Track(fixture, method, Scan(0), calls);

        Assert.Equal(["{0},{}"], calls.Seen);
    }

    [Fact]
    public void AnAddressStillOnTheStackAtTheEndOfTheBlockIsRejected()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Nop), CliValueKind.ManagedAddress));

        var scan = Track(fixture, method, Scan(0), new FakeCalls(handled: true), static _ => 0);

        Assert.Equal([0], scan.Rejected);
    }

    [Fact]
    public void AnAddressPushedByTheBlocksLastInstructionIsRejected()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 0)));

        Assert.Equal([0], Track(fixture, method, Scan(0), new FakeCalls(handled: true)).Rejected);
    }

    [Fact]
    public void ADifferentStackDepthThanTheOneValidatedRejectsTheAddressesBelieved()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Nop), CliValueKind.ManagedAddress, CliValueKind.I4));

        var scan = Track(fixture, method, Scan(0), new FakeCalls(handled: true), static _ => 0);

        Assert.Equal([0], scan.Rejected);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    public void AnInstructionThatCannotHaveConsumedWhatTheStackSaysRejectsEveryAddress(int produced, int nextDepth)
    {
        var fixture = new PromotionFixture();
        var next = Enumerable.Repeat(CliValueKind.I4, nextDepth).ToArray();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.Nop), CliValueKind.ManagedAddress),
            Step(Instruction(2, CilOperation.Nop), next));

        var scan = Track(fixture, method, Scan(0), new FakeCalls(handled: true), _ => produced);

        Assert.Equal([0], scan.Rejected);
    }

    [Fact]
    public void WithNoAddressOnTheStackAnInstructionIsOnlyFollowedToTheNextDepth()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(Instruction(0, CilOperation.Nop)),
            Step(Instruction(1, CilOperation.Nop)),
            Step(LocalAddress(2, 0)),
            Step(Instruction(3, CilOperation.Call, new CilOperand.None()), CliValueKind.ManagedAddress));
        var calls = new FakeCalls(handled: true);

        var scan = Track(fixture, method, Scan(0), calls);

        Assert.Equal(["{0}"], calls.Seen);
        Assert.Empty(scan.Rejected);
    }

    [Fact]
    public void ABlockWithNoReachableInstructionIsSkipped()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 0)));
        method = method with { InstructionEntryStacks = method.InstructionEntryStacks.Remove(0) };
        var calls = new FakeCalls(handled: true);

        var scan = Track(fixture, method, Scan(0), calls);

        Assert.Empty(calls.Seen);
        Assert.Empty(scan.Rejected);
    }

    [Fact]
    public void AFieldAccessTheApplierTakesIsNotJudgedAsAnEscape()
    {
        var fixture = new PromotionFixture();
        var method = fixture.Method([fixture.Int32],
            Step(LocalAddress(0, 0)),
            Step(Instruction(1, CilOperation.LoadField, new CilOperand.None()), CliValueKind.ManagedAddress));
        var scan = Scan(0);
        var fields = new TakingFields();

        new BlockOriginTracker(new FakeCalls(true), fields, new UnmodeledInstructionApplier(new FakeProduced(static _ => 1)))
            .Track(scan, fixture.Request(method, fixture.Target(CliValueKind.Void, fixture.ByRefInt32), ManagedByRefMethodEffects.Empty),
                method.Blocks[method.EntryBlock]);

        Assert.Equal(1, fields.Taken);
        Assert.Empty(scan.Rejected);
    }

    private sealed class TakingFields : IFieldOriginApplier
    {
        public int Taken { get; private set; }

        public bool Apply(AddressOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<int>> origins)
        {
            if (instruction.Operation != CilOperation.LoadField) return false;
            Taken++;
            origins.Clear();
            return true;
        }
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var fields = new UnprojectedFieldOriginApplier();
        var others = new UnmodeledInstructionApplier(new FakeProduced(static _ => 0));
        Assert.Throws<ArgumentNullException>(() => new BlockOriginTracker(null!, fields, others));
        Assert.Throws<ArgumentNullException>(() => new BlockOriginTracker(new FakeCalls(true), null!, others));
        Assert.Throws<ArgumentNullException>(() => new BlockOriginTracker(new FakeCalls(true), fields, null!));
    }
}
