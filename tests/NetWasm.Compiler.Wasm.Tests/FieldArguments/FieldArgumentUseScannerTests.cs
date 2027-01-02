// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;

namespace NetWasm.Compiler.Wasm.Tests.FieldArguments;

public sealed class FieldArgumentUseScannerTests
{
    // Reads the uses it is given by the offset of the instruction that loads the argument, and records the offsets it was
    // asked about.
    private sealed class Uses(Dictionary<int, FieldArgumentUses?> byOffset) : IFieldArgumentUseReader
    {
        public List<int> Asked { get; } = [];

        public FieldArgumentUses? Read(FieldArgumentScan scan, StructuredBlockDefinition block, int index, FieldArgument fieldArgument)
        {
            var offset = block.Instructions[index].Offset;
            Asked.Add(offset);
            return byOffset.TryGetValue(offset, out var uses) ? uses : null;
        }
    }

    private static FieldArgumentUses Forward(int load) => new([new ForwardedUse(load, new ForwardedCall(load + 10, 0))], [], [], []);

    private static FieldArgumentUses ReturnOf(int load) => new([], [new ReturnedUse(load, load + 20)], [], []);

    private static FieldArgumentUses Store(int load) => new([], [], [new StoredUse(load, load + 30)], []);

    private static FieldArgumentUses Read(int load, int last) =>
        new([], [], [], [new FieldReadUse(load, [new ParameterFieldLoad(load + 1, 3, CliValueKind.I4)], last)]);

    private static ScannedFieldArgument? Scan(Uses uses, StructuredMethod method, bool hasFilters = false) =>
        new FieldArgumentUseScanner(uses, new LanePreservationClassifier()).Scan(new(method, PairShape, new HashSet<int>(), new HashSet<int>(), hasFilters), 0, PairArgument);

    private static StructuredMethod Entry(params CilInstruction[] instructions) =>
        Method([], Block(0, Return(90), instructions));

    [Fact]
    public void EveryUseThatReadsTheArgumentInPlaceIsCollectedInOrder()
    {
        var uses = new Uses(new() { [0] = Forward(0), [1] = ReturnOf(1), [2] = Store(2), [3] = Read(3, 3) });

        var scanned = Scan(uses, Entry(
            Arg(0, CilOperation.LoadArgument), Arg(1, CilOperation.LoadArgument), Arg(2, CilOperation.LoadArgument), Arg(3, CilOperation.LoadArgumentAddress)));

        Assert.Equal([new ForwardedUse(0, new ForwardedCall(10, 0))], scanned!.Uses.Forwards);
        Assert.Equal([new ReturnedUse(1, 21)], scanned.Uses.Returns);
        Assert.Equal([new StoredUse(2, 32)], scanned.Uses.Stores);
        Assert.Single(scanned.Uses.Reads);
    }

    [Fact]
    public void ASpanOfInstructionsAFieldReadCoversIsNotReadAgain()
    {
        var uses = new Uses(new() { [0] = Read(0, last: 2), [3] = Forward(3) });

        var scanned = Scan(uses, Entry(
            Arg(0, CilOperation.LoadArgumentAddress), At(1, CilOperation.Duplicate), Arg(2, CilOperation.LoadArgument), Arg(3, CilOperation.LoadArgument)));

        Assert.NotNull(scanned);
        Assert.Equal([0, 3], uses.Asked);
    }

    [Fact]
    public void AnInstructionThatIsNoUseOfTheArgumentIsNotAsked()
    {
        var uses = new Uses(new() { [0] = Forward(0) });

        Scan(uses, Entry(
            Arg(0, CilOperation.LoadArgument), Arg(1, CilOperation.LoadArgument, 1), At(2, CilOperation.Nop), Arg(3, CilOperation.LoadLocal)));

        Assert.Equal([0], uses.Asked);
    }

    [Fact]
    public void AnArgumentStoreIsAUseToAsk()
    {
        var uses = new Uses(new());

        Assert.Null(Scan(uses, Entry(Arg(0, CilOperation.StoreArgument))));
        Assert.Equal([0], uses.Asked);
    }

    [Fact]
    public void AUseThatNeedsTheArgumentInTheFrameMeansItIsNotReadInPlace()
    {
        var uses = new Uses(new() { [0] = Forward(0) });

        Assert.Null(Scan(uses, Entry(Arg(0, CilOperation.LoadArgument), Arg(1, CilOperation.LoadArgument))));
        Assert.Equal([0, 1], uses.Asked);
    }

    [Fact]
    public void AnArgumentUsedOnlyInTheEntryBlockBeforeAnythingCouldCollectIsConfined()
    {
        var uses = new Uses(new() { [1] = Forward(1) });

        Assert.True(Scan(uses, Entry(At(0, CilOperation.Nop), Arg(1, CilOperation.LoadArgument)))!.Confined);
    }

    [Fact]
    public void AnArgumentUsedAfterSomethingCouldCollectIsNotConfined()
    {
        var uses = new Uses(new() { [1] = Forward(1) });

        Assert.False(Scan(uses, Entry(At(0, CilOperation.NewObject), Arg(1, CilOperation.LoadArgument)))!.Confined);
    }

    [Fact]
    public void AnArgumentUsedOutsideTheEntryBlockIsNotConfined()
    {
        var uses = new Uses(new() { [5] = Forward(5) });
        var method = Method([], Block(0, new StructuredFallthroughExit(new(1)), At(0, CilOperation.Nop)), Block(1, Return(90), Arg(5, CilOperation.LoadArgument)));

        Assert.False(Scan(uses, method)!.Confined);
    }

    // The loop reads the argument again after whatever its other block collected.
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    public void AnArgumentALoopThatStartsTheMethodReadsIsNotConfined(int next, bool confined)
    {
        var uses = new Uses(new() { [1] = Forward(1) });
        var method = Method([], Block(0, new StructuredFallthroughExit(new(1)), Arg(1, CilOperation.LoadArgument)),
            Block(1, new StructuredFallthroughExit(new(next)), At(5, CilOperation.NewObject)), Block(2, Return(90)));

        Assert.Equal(confined, Scan(uses, method)!.Confined);
    }

    [Fact]
    public void AMethodWithFiltersReadsOnlyAConfinedArgumentInPlace()
    {
        var uses = new Uses(new() { [1] = Forward(1) });
        var confined = Entry(At(0, CilOperation.Nop), Arg(1, CilOperation.LoadArgument));
        var unconfined = Entry(At(0, CilOperation.NewObject), Arg(1, CilOperation.LoadArgument));

        Assert.True(Scan(uses, confined, hasFilters: true)!.Confined);
        Assert.Null(Scan(uses, unconfined, hasFilters: true));
    }

    [Fact]
    public void AnArgumentNothingUsesIsConfinedAndHasNoUses()
    {
        var scanned = Scan(new Uses(new()), Entry(At(0, CilOperation.Nop)));

        Assert.True(scanned!.Confined);
        Assert.Empty(scanned.Uses.Forwards);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var scanner = new FieldArgumentUseScanner(new Uses(new()), new LanePreservationClassifier());
        var scan = new FieldArgumentScan(Entry(At(0, CilOperation.Nop)), PairShape, new HashSet<int>(), new HashSet<int>(), false);

        Assert.Throws<ArgumentNullException>(() => new FieldArgumentUseScanner(null!, new LanePreservationClassifier()));
        Assert.Throws<ArgumentNullException>(() => new FieldArgumentUseScanner(new Uses(new()), null!));
        Assert.Throws<ArgumentNullException>(() => scanner.Scan(null!, 0, PairArgument));
        Assert.Throws<ArgumentNullException>(() => scanner.Scan(scan, 0, null!));
    }
}
