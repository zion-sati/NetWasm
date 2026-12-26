// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class FieldWriteFinderTests
{
    private readonly FieldWriteFinder _finder = new(new ControlTargetFinder(), new StoredValueFinder());

    // A store of a null or an int32 0 pushed right before it, past a prefix, leaves the field at its default; any
    // other value, static or instance, is a write.
    [Theory]
    [InlineData(CilOperation.LoadInt32, 0, false, CilOperation.StoreField, false)]
    [InlineData(CilOperation.LoadNull, 0, false, CilOperation.StoreField, false)]
    [InlineData(CilOperation.LoadInt32, 0, true, CilOperation.StoreField, false)]
    [InlineData(CilOperation.LoadInt32, 0, false, CilOperation.StoreStaticField, false)]
    [InlineData(CilOperation.LoadInt32, 1, false, CilOperation.StoreField, true)]
    [InlineData(CilOperation.LoadArgument, 1, true, CilOperation.StoreField, true)]
    public void AStoreOfTheDefaultWritesNothing(CilOperation push, int value, bool prefixed, CilOperation store, bool writes)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            push switch
            {
                CilOperation.LoadInt32 => Instruction(1, push, new CilOperand.ConstantI4(value)),
                CilOperation.LoadArgument => Instruction(1, push, new CilOperand.Index(value)),
                _ => Instruction(1, push),
            },
            Instruction(2, prefixed ? CilOperation.Volatile : CilOperation.Nop),
            Instruction(3, store),
            Instruction(4, CilOperation.Return));

        Assert.Equal(writes, Writes(body, 3));
    }

    // `local = field = 0`: the store takes what was pushed before the copy the local keeps.
    [Theory]
    [InlineData(0, CilOperation.Duplicate, false)]
    [InlineData(1, CilOperation.Duplicate, true)]
    [InlineData(0, CilOperation.LoadNull, true)]
    public void AStoreTakesWhatWasPushedBeforeALocalsCopy(int value, CilOperation copy, bool writes)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            Instruction(2, copy),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.StoreField),
            Instruction(5, CilOperation.Return));

        Assert.Equal(writes, Writes(body, 4));
    }

    // `a = b = value` of two instance fields: both stores take the value, whatever it is.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void BothStoresOfAChainedAssignmentTakeItsValue(int value, bool writes)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)),
            Instruction(3, CilOperation.Duplicate),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(5, CilOperation.StoreField),
            Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Instruction(7, CilOperation.StoreField),
            Instruction(8, CilOperation.Return));

        Assert.Equal(writes, Writes(body, 5));
        Assert.Equal(writes, Writes(body, 7));
    }

    // Only +0.0 is what a float field starts as: -0.0 has its sign bit set.
    [Theory]
    [InlineData(0.0, false)]
    [InlineData(-0.0, true)]
    [InlineData(0.5, true)]
    public void AFloatsDefaultIsPositiveZero(double value, bool writes)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4((float)value)),
            Instruction(1, CilOperation.StoreStaticField),
            Instruction(2, CilOperation.LoadFloat64, new CilOperand.ConstantF8(value)),
            Instruction(3, CilOperation.StoreStaticField),
            Instruction(4, CilOperation.Return));

        Assert.Equal(writes, Writes(body, 1));
        Assert.Equal(writes, Writes(body, 3));
    }

    [Theory]
    [InlineData(0L, false)]
    [InlineData(1L << 32, true)]
    public void ALongsDefaultIsZeroInAllItsBits(long value, bool writes)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt64, new CilOperand.ConstantI8(value)),
            Instruction(1, CilOperation.StoreStaticField),
            Instruction(2, CilOperation.Return));

        Assert.Equal(writes, Writes(body, 1));
    }

    // `c ? 0 : x` stored: the store, or a copy or prefix before it, is a join another path enters with its own value.
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    public void AStoreAnotherPathEntersWrites(int joined)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(joined)),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Duplicate),
            Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(6, CilOperation.Volatile),
            Instruction(7, CilOperation.StoreField),
            Instruction(8, CilOperation.Return));

        Assert.True(Writes(body, 7));
    }

    // A store with nothing before it (past a prefix) takes no constant this sees: a write.
    [Fact]
    public void AStoreWithNoPushBeforeItWrites()
    {
        var body = Body(
            Instruction(0, CilOperation.Volatile),
            Instruction(1, CilOperation.StoreStaticField),
            Instruction(2, CilOperation.Return));

        Assert.True(Writes(body, 1));
    }

    // A handler's first instruction is entered by an exception, not by the push before it.
    [Fact]
    public void AStoreAtARegionEntryWrites()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.StoreStaticField),
            Instruction(2, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null)],
        };

        Assert.True(Writes(body, 1));
    }

    // An address written through is a write; one only dropped, as a static field's initialization check, is not.
    [Theory]
    [InlineData(CilOperation.Pop, false)]
    [InlineData(CilOperation.StoreObject, true)]
    public void AnAddressIsAWriteUnlessDropped(CilOperation next, bool writes)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadStaticFieldAddress),
            Instruction(1, next),
            Instruction(2, CilOperation.Return));

        Assert.Equal(writes, Writes(body, 0));
    }

    [Fact]
    public void WritesAreFoundInOrder()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.StoreStaticField),
            Instruction(2, CilOperation.LoadNull),
            Instruction(3, CilOperation.StoreStaticField),
            Instruction(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(5, CilOperation.StoreStaticField),
            Instruction(6, CilOperation.Return));

        Assert.Equal([1, 5], _finder.Find(body));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new FieldWriteFinder(null!, new StoredValueFinder()));
        Assert.Throws<ArgumentNullException>(() => new FieldWriteFinder(new ControlTargetFinder(), null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
    }

    private bool Writes(CilMethodBody body, int index) => _finder.Find(body).Contains(index);
}
