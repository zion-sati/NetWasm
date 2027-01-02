// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshValueLoadReaderTests
{
    private static readonly CilMethodBody Method = Body(new CilBuilder().Return());
    private static readonly CilInstruction Load = new(5, 6, CilOperation.LoadField, new CilOperand.FieldInstance(Link));

    private static FreshFieldLoad? Read(FreshObjectState state, FreshValue? value, params int[] accepted) =>
        new FreshValueLoadReader(new InstanceFieldReader(), new ReferenceSlots(accepted)).Read(Method, state, Load, value);

    private static FreshFieldLoad Slot(CilOperation operation, int index) => new(operation, new CilOperand.Index(index));

    [Fact]
    public void AConstantOrASlotIsPushedAsItIs()
    {
        Assert.Equal(new FreshFieldLoad(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), Read(State(), Number(3)));
        Assert.Equal(Slot(CilOperation.LoadLocal, 2), Read(State(), Local(2)));
        Assert.Equal(Slot(CilOperation.LoadArgument, 2), Read(State(), Argument(2)));
        Assert.Null(Read(State(), null));
    }

    [Fact]
    public void AnObjectIsPushedFromTheLowestSlotThatCanStandForTheField()
    {
        var state = State().In(1, (false, 7), (false, 4)).In(2, (true, 1), (true, 0)).With(1).With(2).With(3);

        Assert.Equal(Slot(CilOperation.LoadLocal, 4), Read(state, Object(1), 0, 1, 4, 7));
        Assert.Equal(Slot(CilOperation.LoadLocal, 7), Read(state, Object(1), 0, 1, 7));
        Assert.Equal(Slot(CilOperation.LoadArgument, 0), Read(state, Object(2), 0, 1));
        // Slots of other objects can, its own cannot, and no slot holds it.
        Assert.Null(Read(state, Object(1), 0, 1));
        Assert.Null(Read(state, Object(3), 0, 1, 4, 7));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var reader = new FreshValueLoadReader(new InstanceFieldReader(), new ReferenceSlots());
        Assert.Throws<ArgumentNullException>(() => new FreshValueLoadReader(null!, new ReferenceSlots()));
        Assert.Throws<ArgumentNullException>(() => new FreshValueLoadReader(new InstanceFieldReader(), null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, State(), Load, Zero));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Method, null!, Load, Zero));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Method, State(), null!, Zero));
    }
}
