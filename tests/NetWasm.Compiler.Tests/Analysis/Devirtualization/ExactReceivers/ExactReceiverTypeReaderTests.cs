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
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class ExactReceiverTypeReaderTests
{
    private static readonly ReceiverFacts Facts = new(
        new(new Dictionary<int, ExactLocal> { [0] = new([7, 8], Derived) }),
        new(new Dictionary<int, CliTypeIdentity>()),
        new(new StorePlaces(new Dictionary<int, int>(), null!)));

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand, bool constrained = false,
        CliTypeIdentity? array = null, int reaching = 8) =>
        new ExactReceiverTypeReader(new Arrays(array), new Stores(reaching)).Read(Body([(operation, operand)]), 0, constrained, Facts);

    [Fact]
    public void ReadsAnArraysTypeOrTheClassAReachingStoreAllocated()
    {
        Assert.Equal(Integers, Read(CilOperation.LoadLocal, new CilOperand.Index(0), array: Integers));
        Assert.Equal(Derived, Read(CilOperation.LoadLocal, new CilOperand.Index(0)));
        Assert.Equal(Derived, Read(CilOperation.LoadLocalAddress, new CilOperand.Index(0), constrained: true, array: Integers));
    }

    [Fact]
    public void ReadsNothingFromOtherReceivers()
    {
        Assert.Null(Read(CilOperation.LoadNull, null));
        Assert.Null(Read(CilOperation.LoadLocal, new CilOperand.Index(0), constrained: true));
        Assert.Null(Read(CilOperation.LoadLocalAddress, new CilOperand.Index(0)));
        Assert.Null(Read(CilOperation.LoadLocal, new CilOperand.Index(1)));
        Assert.Null(Read(CilOperation.LoadLocal, new CilOperand.Index(0), reaching: 9));
    }

    // The dominators only matter to a local that every store gives one allocation, and the stores of locals only to a load of one.
    [Fact]
    public void ComputesOnlyWhatTheReceiverNeeds()
    {
        var facts = new ReceiverFacts(new(new Dictionary<int, ExactLocal>()), new(static () => throw new InvalidOperationException()),
            new(static () => throw new InvalidOperationException()));
        var reader = new ExactReceiverTypeReader(new Arrays(null), new Stores(8));

        Assert.Null(reader.Read(Body([(CilOperation.LoadArgument, new CilOperand.Index(0))]), 0, constrained: false, facts));
        Assert.Null(reader.Read(Body([(CilOperation.LoadLocalAddress, new CilOperand.Index(0))]), 0, constrained: true, facts));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ExactReceiverTypeReader(null!, new Stores(0)));
        Assert.Throws<ArgumentNullException>(() => new ExactReceiverTypeReader(new Arrays(null), null!));
    }

    private sealed class Arrays(CliTypeIdentity? type) : IPushedArrayTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals) => type;
    }

    private sealed class Stores(int reaching) : IStoreReachDecider
    {
        public bool Reaches(CilMethodBody body, IReadOnlyDictionary<int, int> blocks, DominatorTree dominators, int store, int load) =>
            store == reaching;
    }
}
