// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ByRefInstructionApplierTests
{
    [Fact]
    public void AnArgumentsAddressStartsAtIt() =>
        AssertApplies(CilOperation.LoadArgumentAddress, [], produced: [3], operand: ByRefFixtures.Index(3));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReadArgumentStartsAtItWhenItIsAnAddress(bool address) =>
        AssertApplies(CilOperation.LoadArgument, [], produced: address ? [2] : [], operand: ByRefFixtures.Index(2),
            argument: address ? ByRefFixtures.PairAddress : ByRefFixtures.Int);

    [Theory]
    [InlineData(0, 6)]
    [InlineData(1, null)]
    public void AReadLocalGivesItsOriginsWhenItIsAnAddress(int local, int? origin) =>
        AssertApplies(CilOperation.LoadLocal, [], produced: origin is { } value ? [value] : [], operand: ByRefFixtures.Index(local));

    [Theory]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.LoadArrayElementAddress)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress)]
    [InlineData(CilOperation.Duplicate)]
    public void AnAddressInsideOrACopyKeepsTheTopsOrigins(CilOperation operation) =>
        AssertApplies(operation, [[1], [2]], produced: [2]);

    [Theory]
    [InlineData(CilOperation.Add, CliValueKind.ManagedAddress)]
    [InlineData(CilOperation.Subtract, CliValueKind.ManagedAddress)]
    [InlineData(CilOperation.Add, CliValueKind.NativeInt)]
    public void ArithmeticKeepsBothOriginsWhenItLeavesAnAddress(CilOperation operation, CliValueKind result) =>
        AssertApplies(operation, [[1], [2]], produced: result == CliValueKind.ManagedAddress ? [1, 2] : [], outgoing: result);

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.NewObject)]
    public void ACallIsAppliedByItsActor(CilOperation operation) => AssertApplies(operation, [[1]], produced: [8], written: [9]);

    [Theory]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.CompareExchange)]
    [InlineData(CilOperation.InitializeArrayData)]
    public void AUseNotProvedReadOnlyMayWriteAndKeepAll(CilOperation operation) =>
        AssertApplies(operation, [[1], [2]], written: [1, 2], escaped: [1, 2]);

    [Theory]
    [InlineData(CilOperation.StoreObject, true)]
    [InlineData(CilOperation.CopyObject, false)]
    public void AnObjectStoreWritesItsDestinationAndKeepsTheValueItStores(CilOperation operation, bool keeps) =>
        AssertApplies(operation, [[1], [2]], written: [1], escaped: keeps ? [2] : []);

    [Fact]
    public void AnInitializedObjectIsWritten() => AssertApplies(CilOperation.InitializeObject, [[1], [2]], written: [2]);

    [Theory]
    [InlineData(CilOperation.CopyBlock)]
    [InlineData(CilOperation.InitializeBlock)]
    public void ABlockWritesItsDestination(CilOperation operation) => AssertApplies(operation, [[1], [2], [3]], written: [1]);

    [Fact]
    public void AFieldStoreWritesTheReceiverAndKeepsTheValue() =>
        AssertApplies(CilOperation.StoreField, [[1], [2]], written: [1], escaped: [2]);

    [Theory]
    [InlineData(CilOperation.StoreStaticField)]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreArrayElementReference)]
    [InlineData(CilOperation.StoreRectangularArrayElement)]
    public void AStoreElsewhereKeepsTheValue(CilOperation operation) => AssertApplies(operation, [[1], [2]], escaped: [2]);

    // Argument 1 is pointed at what the top of the stack may alias.
    [Theory]
    [InlineData(new[] { 2 }, new[] { 2 })]
    [InlineData(new[] { 1 }, new int[0])]
    [InlineData(new[] { 1, 2, 3 }, new[] { 2, 3 })]
    [InlineData(new int[0], new int[0])]
    public void AnArgumentPointedAtAnotherMayWriteAndKeepIt(int[] top, int[] unknown) =>
        AssertApplies(CilOperation.StoreArgument, [[4], [.. top]], written: unknown, escaped: unknown, operand: ByRefFixtures.Index(1));

    [Fact]
    public void AReturnedAddressIsReturnedAndAnotherValueIsNot()
    {
        AssertApplies(CilOperation.Return, [[1]], returned: [1], result: ByRefFixtures.PairAddress);
        AssertApplies(CilOperation.Return, [], result: ByRefFixtures.PairAddress);
        AssertApplies(CilOperation.Return, [[1]], result: ByRefFixtures.Int);
    }

    [Theory]
    [InlineData(CilOperation.Pop)]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.Throw)]
    public void AReadDoesNothingToWhatItReads(CilOperation operation) => AssertApplies(operation, [[1], [2]]);

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ByRefInstructionApplier(null!, new Calls()));
        Assert.Throws<ArgumentNullException>(() => new ByRefInstructionApplier(new FixedArguments(ByRefFixtures.Int), null!));
    }

    // Local 0 is an address that may alias origin 6, local 1 a number; the instruction consumes the whole stack.
    private static void AssertApplies(CilOperation operation, ImmutableArray<ImmutableHashSet<int>> stack, int[]? produced = null,
        int[]? written = null, int[]? escaped = null, int[]? returned = null, CilOperand? operand = null,
        CliTypeIdentity? argument = null, CliTypeIdentity? result = null, CliValueKind outgoing = CliValueKind.I4)
    {
        var definition = ByRefFixtures.Method(1, result ?? ByRefFixtures.Void, ByRefFixtures.PairAddress);
        ImmutableArray<CilInstruction> code = result is null
            ? [ByRefFixtures.I(0, CilOperation.Return)]
            : [ByRefFixtures.I(0, CilOperation.LoadNull), ByRefFixtures.I(1, CilOperation.Throw)];
        var method = ByRefFixtures.Body(new Methods(), definition, [ByRefFixtures.PairAddress, ByRefFixtures.Int], [], [.. code]);
        var marks = new ByRefEffectMarks();

        var origins = new ByRefInstructionApplier(new FixedArguments(argument ?? ByRefFixtures.Int), new Calls()).Apply(
            new(ByRefFixtures.Request(method), ByRefFixtures.I(0, operation, operand), stack, [[6], [7]], stack, [outgoing]), marks);

        Assert.Equal(produced ?? [], origins.Order());
        ByRefFixtures.AssertEffects(marks.ToEffects(), written ?? [], escaped ?? [], returned ?? []);
    }

    // A call writes origin 9 and its result aliases origin 8.
    private sealed class Calls : IManagedCallEffectApplier
    {
        public ImmutableHashSet<int> Apply(ByRefBodyRequest request, CilInstruction instruction,
            IReadOnlyList<ImmutableHashSet<int>> stack, ByRefEffectMarks marks)
        {
            marks.Write([9]);
            return [8];
        }
    }
}
