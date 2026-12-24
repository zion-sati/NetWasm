// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshFieldValueReaderTests
{
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity Boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Double = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity Unsigned = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
    private static readonly CliTypeIdentity Native = CliTypeIdentity.Primitive("i", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity NativeUnsigned = CliTypeIdentity.Primitive("u", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Line = CliTypeIdentity.Named(Assembly, "Fixture", "Line", isValueType: true);
    private static readonly CilMethodBody Method = Body(new CilBuilder().Return());

    // The slot's type, by its number.
    private sealed class Slots(params CliTypeIdentity[] types) : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, Slot slot) => types.ElementAtOrDefault(slot.Index);
    }

    private static FreshFieldValueReader Reader(params CliTypeIdentity[] slots) => new(new Slots(slots), new ReferenceSlots(0), new FakeTypes());

    private static bool Keeps(CliTypeIdentity field, FreshValue? value, params CliTypeIdentity[] slots)
    {
        var kept = Reader(slots).Read(Method, field, value);
        Assert.True(kept is null || kept.Equals(value));
        return kept is not null;
    }

    [Fact]
    public void AConstantIsKeptWhereItFits()
    {
        Assert.True(Keeps(Int32, Number(300)));
        Assert.True(Keeps(Byte, Number(255)));
        Assert.False(Keeps(Byte, Number(256)));
        Assert.False(Keeps(Byte, Number(-1)));
        Assert.True(Keeps(Int64, new FreshValue.Constant(CilOperation.LoadInt64, new CilOperand.ConstantI8(1L << 40))));
        Assert.True(Keeps(Reference, Null));
        // The stack kinds must agree.
        Assert.False(Keeps(Int64, Number(1)));
        Assert.False(Keeps(Native, Number(1)));
        Assert.False(Keeps(Int32, new FreshValue.Constant(CilOperation.LoadInt64, new CilOperand.ConstantI8(1))));
        Assert.False(Keeps(Int32, Null));
        Assert.False(Keeps(Single, new FreshValue.Constant(CilOperation.LoadFloat32, new CilOperand.ConstantF4(1))));
        Assert.False(Keeps(Int32, null));
    }

    [Fact]
    public void AnObjectIsKeptByAReference()
    {
        Assert.True(Keeps(Reference, Object(1)));
        Assert.False(Keeps(Native, Object(1)));
    }

    [Fact]
    public void ASlotIsKeptByAFieldOfItsKind()
    {
        Assert.True(Keeps(Int32, Local(0), Int32));
        Assert.True(Keeps(Int32, Local(0), Unsigned));
        Assert.True(Keeps(Int32, Argument(0), Byte));
        Assert.True(Keeps(Int64, Local(1), Int32, Int64));
        Assert.True(Keeps(Single, Local(0), Single));
        Assert.True(Keeps(Double, Local(0), Double));
        Assert.True(Keeps(Point, Local(0), Point));
        Assert.True(Keeps(Native, Local(0), Native));
        // It would be widened, narrowed or read as another struct.
        Assert.False(Keeps(Single, Local(0), Double));
        Assert.False(Keeps(Int64, Local(0), Int32));
        Assert.False(Keeps(Byte, Local(0), Int32));
        Assert.False(Keeps(Boolean, Local(0), Boolean));
        Assert.False(Keeps(Point, Local(0), Line));
        Assert.False(Keeps(Native, Local(0), NativeUnsigned));
        Assert.False(Keeps(Int32, Local(3), Int32));
    }

    [Fact]
    public void AReferenceSlotIsKeptWhereItCanStandForTheField()
    {
        Assert.True(Keeps(Reference, Local(0), Reference));
        Assert.False(Keeps(Reference, Local(1), Reference, Reference));
        Assert.False(Keeps(Int32, Local(0), Reference));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FreshFieldValueReader(null!, new ReferenceSlots(), new FakeTypes()));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldValueReader(new Slots(), null!, new FakeTypes()));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldValueReader(new Slots(), new ReferenceSlots(), null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, Int32, Zero));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Method, null!, Zero));
    }
}
