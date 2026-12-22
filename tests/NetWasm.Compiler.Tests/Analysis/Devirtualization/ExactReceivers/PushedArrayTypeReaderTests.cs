// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class PushedArrayTypeReaderTests
{
    private static readonly Dictionary<int, CliTypeIdentity> Known = new() { [0] = Longs };

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand, CliTypeIdentity? declared = null)
    {
        var body = Body([(operation, operand)], locals: [Base, Integers]);
        return new PushedArrayTypeReader(new Declared(declared), new Returned()).Read(body, body.Instructions[0], Known);
    }

    [Fact]
    public void ReadsALocalFromWhatItIsKnownToHoldOrItsDeclaration()
    {
        Assert.Equal(Longs, Read(CilOperation.LoadLocal, new CilOperand.Index(0)));
        Assert.Equal(Integers, Read(CilOperation.LoadLocal, new CilOperand.Index(1)));
        Assert.Null(Read(CilOperation.LoadLocal, new CilOperand.Index(2)));
        Assert.Null(Read(CilOperation.LoadLocal, new CilOperand.Index(-1)));
    }

    [Fact]
    public void ReadsACallsResult()
    {
        Assert.Equal(Longs, Read(CilOperation.Call, new CilOperand.MethodInstance(Method(Base, returns: Longs))));
        Assert.Equal(Integers, Read(CilOperation.Call, new CilOperand.MethodInstance(Method(Base, returns: Base))));
        Assert.Equal(Longs, Read(CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(Base, returns: Longs))));
        Assert.Null(Read(CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(Base, returns: Base))));
    }

    [Fact]
    public void ReadsOtherInstructionsAsDeclaredAndKeepsOnlyClosedSzArrays()
    {
        Assert.Equal(Longs, Read(CilOperation.LoadField, null, Longs));
        Assert.Null(Read(CilOperation.LoadField, null, Base));
        Assert.Null(Read(CilOperation.LoadField, null, CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(false, 0))));
        Assert.Null(Read(CilOperation.LoadNull, null));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PushedArrayTypeReader(null!, new Returned()));
        Assert.Throws<ArgumentNullException>(() => new PushedArrayTypeReader(new Declared(null), null!));
    }

    private sealed class Declared(CliTypeIdentity? type) : IDeclaredArrayTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) => type;
    }

    private sealed class Returned : IReturnedArrayTypeReader
    {
        public CliTypeIdentity? Read(MethodInstanceModel method) => Integers;
    }
}
