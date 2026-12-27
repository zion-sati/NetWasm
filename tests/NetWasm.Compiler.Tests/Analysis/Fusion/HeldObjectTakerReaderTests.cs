// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class HeldObjectTakerReaderTests
{
    private static readonly HeldObjectTakerReader Reader = new(new InstanceFieldReader(), new OperandMethodResolver());

    // What is on the stack where the last instruction of the code takes it: the producer 7 is the object's load.
    private static ImmutableArray<CliTypeIdentity>? Read(CilBuilder code, params int[] producers)
    {
        var instructions = code.Build();
        return Reader.Read(instructions, instructions.Length - 1, [.. producers], 7);
    }

    private static CilOperand.MethodInstance Called(bool isStatic) => new(Method(2, "Take", isStatic, Pair, Int32, Int64));

    [Fact]
    public void AFieldsStoreTakesItsObjectUnderTheFieldsType() =>
        Assert.Equal([Int64], Read(new CilBuilder().Access(CilOperation.StoreField, Second), 1, 7, 2)!.Value.AsEnumerable());

    [Fact]
    public void TheValueAFieldsStoreTakesIsNotItsObject() =>
        Assert.Null(Read(new CilBuilder().Access(CilOperation.StoreField, Second), 1, 7));

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void ACallTakesItsReceiverUnderEveryParameter(CilOperation operation) =>
        Assert.Equal([Int32, Int64], Read(new CilBuilder().Op(operation, Called(isStatic: false)), 1, 7, 2, 3)!.Value.AsEnumerable());

    [Fact]
    public void ACallTakesAnArgumentUnderThoseAfterIt()
    {
        Assert.Equal([Int64], Read(new CilBuilder().Op(CilOperation.Call, Called(isStatic: true)), 1, 7, 2)!.Value.AsEnumerable());
        Assert.Empty(Read(new CilBuilder().Op(CilOperation.Call, Called(isStatic: true)), 1, 2, 7)!.Value);
    }

    [Fact]
    public void ACallThatNamesNoMethodOrTakesLessTellsNothing()
    {
        Assert.Null(Read(new CilBuilder().Op(CilOperation.Call), 7));
        Assert.Null(Read(new CilBuilder().Op(CilOperation.Call, Called(isStatic: true)), 7, 1, 2, 3));
    }

    [Fact]
    public void AnInstructionBehindAPrefixAndAnyOtherTellNothing()
    {
        Assert.Null(Read(new CilBuilder().Op(CilOperation.Volatile).Access(CilOperation.StoreField, Second), 7, 1));
        Assert.Null(Read(new CilBuilder().Op(CilOperation.Pop), 7));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new HeldObjectTakerReader(null!, new OperandMethodResolver()));
        Assert.Throws<ArgumentNullException>(() => new HeldObjectTakerReader(new InstanceFieldReader(), null!));
    }
}
