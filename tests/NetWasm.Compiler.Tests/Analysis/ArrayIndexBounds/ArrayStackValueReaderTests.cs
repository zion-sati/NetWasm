// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// What each value on the stack is where a block's last instruction starts.
public sealed class ArrayStackValueReaderTests
{
    private static readonly Dictionary<CilOperation, (int Pops, int Pushes)> Table = new()
    {
        [CilOperation.LoadInt32] = (0, 1),
        [CilOperation.LoadNull] = (0, 1),
        [CilOperation.Pop] = (1, 0),
        [CilOperation.LoadArrayLength] = (1, 1),
        [CilOperation.ConvertInt32] = (1, 1),
    };

    private readonly ArrayStackValueReader _reader = new(new Effects(), new SlotAccessReader());

    [Fact]
    public void ALoadGivesItsSlot() =>
        Assert.Equal([Slot(true, 1), Slot(false, 2)], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.LoadLocal, Idx(2), Integer), Op(CilOperation.Return)));

    [Fact]
    public void ALoadOfASlotWhoseAddressIsTakenGivesNothing() =>
        Assert.Equal([ArrayStackValue.Unknown, Slot(false, 2)], Read([(true, 1)], Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.LoadLocal, Idx(2), Integer), Op(CilOperation.Return)));

    [Fact]
    public void AnInstructionStartingWithMoreValuesThanTheBlockKnowsStartsFromUnknownOnes() =>
        Assert.Equal([ArrayStackValue.Unknown, ArrayStackValue.Unknown, Slot(true, 1)],
            Read(Op(CilOperation.LoadArgument, Idx(1), Integer, Integer), Op(CilOperation.Return)));

    // A store takes the value it stores off, and a value read from the slot before is its old one.
    [Fact]
    public void AStoreForgetsAnEarlierReadOfItsSlot() =>
        Assert.Equal([ArrayStackValue.Unknown], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.LoadArgument, Idx(2), Integer), Op(CilOperation.StoreArgument, Idx(1), Integer, Integer),
            Op(CilOperation.Return)));

    [Fact]
    public void AStoreKeepsAReadOfAnotherSlot() =>
        Assert.Equal([Slot(true, 3)], Read(Op(CilOperation.LoadArgument, Idx(3)),
            Op(CilOperation.LoadArgument, Idx(2), Integer), Op(CilOperation.StoreArgument, Idx(1), Integer, Integer),
            Op(CilOperation.Return)));

    [Fact]
    public void AStoreKeepsAValueThatIsNotASlotRead() =>
        Assert.Equal([ArrayStackValue.Unknown], Read(Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Op(CilOperation.LoadArgument, Idx(2), Integer), Op(CilOperation.StoreArgument, Idx(1), Integer, Integer),
            Op(CilOperation.Return)));

    [Fact]
    public void ADuplicateCarriesTheValue() =>
        Assert.Equal([Slot(true, 1), Slot(true, 1)], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.Duplicate, None, Integer), Op(CilOperation.Return)));

    [Fact]
    public void TheLengthOfASlotsArrayIsALength() =>
        Assert.Equal([Length(true, 1)], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.LoadArrayLength, None, Integer), Op(CilOperation.Return)));

    [Fact]
    public void TheLengthOfAnythingElseIsUnknown() =>
        Assert.Equal([ArrayStackValue.Unknown], Read(Op(CilOperation.LoadNull),
            Op(CilOperation.LoadArrayLength, None, Reference), Op(CilOperation.Return)));

    [Theory]
    [InlineData(CilOperation.ConvertInt32)]
    [InlineData(CilOperation.ConvertInt32Unsigned)]
    [InlineData(CilOperation.ConvertInt64)]
    [InlineData(CilOperation.ConvertInt64Unsigned)]
    [InlineData(CilOperation.ConvertNativeInt)]
    [InlineData(CilOperation.ConvertNativeUInt)]
    public void AConversionKeepsALength(CilOperation conversion) =>
        Assert.Equal([Length(true, 1)], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.LoadArrayLength, None, Integer), Op(conversion, None, Integer), Op(CilOperation.Return)));

    [Fact]
    public void AConversionOfASlotsValueIsUnknown() =>
        Assert.Equal([ArrayStackValue.Unknown], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.ConvertInt32, None, Integer), Op(CilOperation.Return)));

    // An instruction whose effect is unknown ends what the block's stack says; the next one's depth starts it again.
    [Fact]
    public void AnInstructionWhoseEffectIsUnknownEndsWhatTheStackSays() =>
        Assert.Equal([Slot(true, 2)], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.Call, Idx(0), Integer), Op(CilOperation.LoadArgument, Idx(2)), Op(CilOperation.Return)));

    [Fact]
    public void AnInstructionWithAnEffectPopsAndPushesUnknownValues() =>
        Assert.Equal([Slot(true, 1)], Read(Op(CilOperation.LoadArgument, Idx(1)),
            Op(CilOperation.LoadNull, None, Integer), Op(CilOperation.Pop, None, Integer, Reference), Op(CilOperation.Return)));

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var flow = Flow([Op(CilOperation.Return)]);
        var block = Block(flow, 0);
        var exposed = new HashSet<Slot>();

        Assert.Throws<ArgumentNullException>(() => new ArrayStackValueReader(null!, new SlotAccessReader()));
        Assert.Throws<ArgumentNullException>(() => new ArrayStackValueReader(new Effects(), null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, block, exposed));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(flow, null!, exposed));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(flow, block, null!));
    }

    private ArrayStackValue[] Read(params Step[] code) => Read([], code);

    private ArrayStackValue[] Read(Slot[] exposed, params Step[] code)
    {
        var flow = Flow(code);
        return [.. _reader.Read(flow, Block(flow, 0), exposed.ToHashSet())];
    }

    private static ArrayStackValue Slot(bool argument, int index) => new(ArrayStackValueKind.Slot, (argument, index));

    private static ArrayStackValue Length(bool argument, int index) => new(ArrayStackValueKind.Length, (argument, index));

    private sealed class Effects : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) =>
            Table.TryGetValue(instruction.Operation, out var effect) ? effect : null;
    }
}
