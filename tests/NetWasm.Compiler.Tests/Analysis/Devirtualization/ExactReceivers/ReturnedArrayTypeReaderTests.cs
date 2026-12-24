// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using System;
using System.Linq;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class ReturnedArrayTypeReaderTests
{
    // Declared to return an interface.
    private static readonly MethodInstanceModel Getter = Method(Base, returns: Base, isStatic: true);

    private static (CilOperation, CilOperand?) Creation(CliValueKind element = CliValueKind.I4) =>
        (CilOperation.NewArray, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(element)));

    private static readonly (CilOperation, CilOperand?) Return = (CilOperation.Return, null);
    private static readonly (CilOperation, CilOperand?) Nop = (CilOperation.Nop, null);

    private static CliTypeIdentity? Read(MethodInstanceModel method, params (CilOperation, CilOperand?)[] steps) =>
        new ReturnedArrayTypeReader(new Bodies(steps.Length == 0 ? null : Body(steps)), new Declared(), new NonFallthroughEntryFinder()).Read(method);

    [Fact]
    public void ReadsTheTypeEveryReturnGives()
    {
        Assert.Equal(Integers, Read(Getter, Creation(), Nop, Return));
        Assert.Equal(Integers, Read(Getter, Creation(), Return, Creation(), Return));
        Assert.Equal(Integers, Read(Method(Base, returns: Base, isVirtual: true, isFinal: true), Creation(), Return));
    }

    [Fact]
    public void ReadsNothingFromOtherMethods()
    {
        Assert.Null(Read(Method(Base, returns: CliTypeIdentity.FromStackKind(CliValueKind.I4), isStatic: true), Creation(), Return));
        Assert.Null(Read(Method(Base, returns: Base, isStatic: true, body: false), Creation(), Return));
        Assert.Null(Read(Method(Base, returns: Base, isVirtual: true), Creation(), Return));
        Assert.Null(Read(Getter));
    }

    [Fact]
    public void ReadsNothingWhereAReturnGivesAnotherValue()
    {
        Assert.Null(Read(Getter, Return));
        Assert.Null(Read(Getter, Nop, Return));
        Assert.Null(Read(Getter, (CilOperation.LoadNull, null), Return));
        Assert.Null(Read(Getter, (CilOperation.LoadField, null), Return));
        Assert.Null(Read(Getter, Creation(), Return, Creation(CliValueKind.I8), Return));
        // A branch reaches the return with another value.
        Assert.Null(Read(Getter, Creation(), Return, (CilOperation.Branch, new CilOperand.BranchTarget(1))));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedArrayTypeReader(null!, new Declared(), new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArrayTypeReader(new Bodies(null), null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedArrayTypeReader(new Bodies(null), new Declared(), null!));
    }

    private sealed class Declared : IDeclaredArrayTypeReader
    {
        public CliTypeIdentity? Read(CilInstruction instruction) =>
            instruction.Operand is CilOperand.TypeIdentity { Value: var element } ? CliTypeIdentity.SzArray(element) : null;
    }
}
