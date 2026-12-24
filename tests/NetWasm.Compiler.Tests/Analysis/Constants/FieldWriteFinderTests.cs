// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class FieldWriteFinderTests
{
    private readonly FieldWriteFinder _finder = new(new ControlTargetFinder());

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

    // `c ? 0 : x` stored: the store, or a prefix before it, is a join another path enters with its own value.
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void AStoreAnotherPathEntersWrites(int joined)
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(joined)),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Volatile),
            Instruction(5, CilOperation.StoreField),
            Instruction(6, CilOperation.Return));

        Assert.True(Writes(body, 5));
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
        Assert.Throws<ArgumentNullException>(() => new FieldWriteFinder(null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
    }

    private bool Writes(CilMethodBody body, int index) => _finder.Find(body).Contains(index);
}
