// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads.ArgumentLoadsKit;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.ArgumentLoads;

public sealed class PassedStructReaderTests
{
    [Theory]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void AWholeLoadOfAStructOfFewFieldsHasItsType(CilOperation load) => Assert.Equal(Pair, Read(load, 0));

    // An address of one, a number, a struct of five fields, and one whose size its declaration sets.
    [Fact]
    public void AnyOtherInstructionHasNone()
    {
        Assert.Null(Read(CilOperation.LoadLocalAddress, 0));
        Assert.Null(Read(CilOperation.LoadLocal, 2));
        Assert.Null(Read(CilOperation.LoadLocal, 3));
        Assert.Null(Read(CilOperation.LoadLocal, 0, new PairShapes(declaredSize: true)));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PassedStructReader(null!, new PairShapes()));
        Assert.Throws<ArgumentNullException>(() => new PassedStructReader(SlotTypes, null!));
        Assert.Throws<ArgumentNullException>(() => Passed().Read(null!, new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(0))));
    }

    private static CliTypeIdentity? Read(CilOperation operation, int slot, PairShapes? shapes = null) =>
        Passed(shapes).Read(Passing(new CilBuilder().Return()), new CilInstruction(0, 1, operation, new CilOperand.Index(slot)));
}
