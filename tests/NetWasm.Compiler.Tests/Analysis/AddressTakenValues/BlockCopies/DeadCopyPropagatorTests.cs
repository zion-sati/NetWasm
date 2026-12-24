// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// A folded copy, ldloc source then stloc destination, goes when nothing else stores or addresses the destination, and
// the copy's block alone reads it, after it, of a source that is not stored or addressed before those reads.
public sealed class DeadCopyPropagatorTests
{
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.Named(Assembly, "Fixture", "Reference", isValueType: false);

    private readonly DeadCopyPropagator _propagator = new(new SlotAccessCounter(), new NonFallthroughEntryFinder());

    [Fact]
    public void AReadOfTheDestinationTakesTheSourceAndTheCopyGoes()
    {
        var body = Body([Big, Big, Big], code => code
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        var propagated = _propagator.Propagate(body, [1]);

        Assert.Equal([CilOperation.LoadLocal, CilOperation.Pop, CilOperation.Return], propagated.Instructions.Select(static i => i.Operation));
        Assert.Equal(0, ((CilOperand.Index)propagated.Instructions[0].Operand).Value);
    }

    [Fact]
    public void EveryReadOfTheDestinationTakesTheSource()
    {
        var body = Body([Big, Big, Big], code => code
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        var propagated = _propagator.Propagate(body, [1]);

        Assert.Equal(5, propagated.Instructions.Length);
        Assert.All(propagated.Instructions.Where(static i => i.Operation == CilOperation.LoadLocal),
            load => Assert.Equal(0, ((CilOperand.Index)load.Operand).Value));
    }

    [Fact]
    public void AStoreOfTheSourceAfterTheLastReadChangesNothing()
    {
        var body = Body([Big, Big, Big], code => code
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 2).Local(CilOperation.StoreLocal, 0).Return());

        Assert.Equal(5, _propagator.Propagate(body, [1]).Instructions.Length);
    }

    [Fact]
    public void ACopyThatWasNotFoldedStays()
    {
        var body = Body([Big, Big, Big], code => Read(code));

        Assert.Same(body, _propagator.Propagate(body, []));
    }

    [Fact]
    public void ADestinationStoredAgainStays()
    {
        var body = Body([Big, Big, Big], code => Read(code).Local(CilOperation.LoadLocal, 2).Local(CilOperation.StoreLocal, 1).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void ALocalWhoseAddressIsTakenStays(int addressed)
    {
        var body = Body([Big, Big, Big], code => Read(code).Local(CilOperation.LoadLocalAddress, addressed).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void AReadAfterABranchTargetStays()
    {
        var body = Body([Big, Big, Big], code => code
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "read").Label("read")
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void AReadAfterTheSourceIsStoredStays()
    {
        var body = Body([Big, Big, Big], code => code
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 2).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void ACopyThatIsABranchTargetStays()
    {
        var body = Body([Big, Big, Big], code => code
            .Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "store")
            .Local(CilOperation.LoadLocal, 0).Label("store").Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void AStoreThatDoesNotFollowALocalLoadStays()
    {
        var body = Body([Big, Big, Big], code => code
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void ACopyOfALocalOntoItselfStays()
    {
        var body = Body([Big, Big, Big], code => code
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void ADestinationWithoutADeclaredTypeStays()
    {
        var body = Body([Big, Big], code => code
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 2)
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.Pop).Return());

        Assert.Same(body, _propagator.Propagate(body, [2]));
    }

    [Fact]
    public void ADestinationThatIsNoValueTypeStays()
    {
        var body = Body([Reference, Reference], code => Read(code).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void LocalsOfTwoTypesStay()
    {
        var body = Body([Big, Int64Local], code => Read(code).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void ADestinationReadOnlyBeforeTheCopyStays()
    {
        var body = Body([Big, Big], code => code
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1).Return());

        Assert.Same(body, _propagator.Propagate(body, [1]));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new DeadCopyPropagator(null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new DeadCopyPropagator(new SlotAccessCounter(), null!));
    }

    // The folded copy of local 0 into local 1, then one read of local 1.
    private static CilBuilder Read(CilBuilder code) => code
        .Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 1)
        .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop);
}
