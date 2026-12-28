// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NetWasm.Compiler.Analysis.Devirtualization;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class PushedArrayTypeReaderTests
{
    private static readonly Dictionary<int, CliTypeIdentity> Known = new() { [0] = Longs };

    private static readonly CliTypeIdentity Objects = CliTypeIdentity.SzArray(Base);

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand, CliTypeIdentity? declared = null)
    {
        var body = Body([(operation, operand)], locals: [Base, Integers]);
        return new PushedArrayTypeReader(new Declared(declared), new Returned(), new Slots()).Read(body, body.Instructions[0], Known);
    }

    [Fact]
    public void ReadsALocalFromWhatItIsKnownToHoldOrItsDeclaration()
    {
        Assert.Equal(Longs, Read(CilOperation.LoadLocal, new CilOperand.Index(0)));
        Assert.Equal(Integers, Read(CilOperation.LoadLocal, new CilOperand.Index(1)));
        Assert.Null(Read(CilOperation.LoadLocal, new CilOperand.Index(2)));
    }

    // Argument 0 isn't the local 0 that is known to hold another array.
    [Fact]
    public void ReadsAnArgumentFromItsDeclaration()
    {
        Assert.Equal(Objects, Read(CilOperation.LoadArgument, new CilOperand.Index(0)));
        Assert.Null(Read(CilOperation.LoadArgument, new CilOperand.Index(1)));
        Assert.Null(Read(CilOperation.LoadArgument, new CilOperand.Index(2)));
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
        Assert.Throws<ArgumentNullException>(() => new PushedArrayTypeReader(null!, new Returned(), new Slots()));
        Assert.Throws<ArgumentNullException>(() => new PushedArrayTypeReader(new Declared(null), null!, new Slots()));
        Assert.Throws<ArgumentNullException>(() => new PushedArrayTypeReader(new Declared(null), new Returned(), null!));
    }

    // An array may be of another type than the one read here, which only a call's target doesn't depend on.
    [Fact]
    public void OnlyTheDevirtualizerOfReceiversAsksForIt()
    {
        Type[] Askers(Type asked) => [.. typeof(PushedArrayTypeReader).Assembly.GetTypes()
            .Where(type => type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Any(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType == asked)))
            .OrderBy(type => type.Name, StringComparer.Ordinal)];

        Assert.Equal([typeof(ArrayLocalFinder), typeof(ExactReceiverDevirtualizer), typeof(ExactReceiverTypeReader)], Askers(typeof(IPushedArrayTypeReader)));
        Assert.Equal([typeof(ExactReceiverDevirtualizer)], Askers(typeof(IArrayLocalFinder)));
        Assert.Equal([typeof(ExactReceiverDevirtualizer)], Askers(typeof(IExactReceiverTypeReader)));
    }

    private sealed class Declared(CliTypeIdentity? type) : IDeclaredArrayTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) => type;
    }

    private sealed class Slots : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot) => slot switch
        {
            (true, 0) => Objects,
            (true, 1) => Base,
            (false, 1) => Integers,
            _ => null,
        };
    }

    private sealed class Returned : IReturnedArrayTypeReader
    {
        public CliTypeIdentity? Read(MethodInstanceModel method) => Integers;
    }
}
