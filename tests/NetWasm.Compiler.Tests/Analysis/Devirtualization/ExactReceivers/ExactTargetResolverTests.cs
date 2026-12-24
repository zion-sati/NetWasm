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

public sealed class ExactTargetResolverTests
{
    private static readonly MethodInstanceModel Declaration = Method(Base, isVirtual: true);
    private static readonly MethodInstanceModel Implementation = Method(Derived, isVirtual: true, token: 2);
    private static readonly MethodInstanceModel Helper = Method(Base, isStatic: true, token: 3);
    private static readonly (CilOperation, CilOperand?) Argument = (CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly (CilOperation, CilOperand?) Length = (CilOperation.LoadArrayLength, null);

    private static MethodInstanceModel? Resolve(CliTypeIdentity receiver, MethodInstanceModel? target,
        params (CilOperation, CilOperand?)[] helper) =>
        new ExactTargetResolver(new Targets(target), new Bodies(helper.Length == 0 ? null : Body(helper))).Resolve(Declaration, receiver);

    [Fact]
    public void ResolvesAManagedImplementation() => Assert.Same(Implementation, Resolve(Derived, Implementation));

    [Fact]
    public void ResolvesNothingWithoutOne()
    {
        Assert.Null(Resolve(Derived, null));
        Assert.Null(Resolve(Derived, Method(Derived, body: false)));
    }

    [Fact]
    public void ResolvesAnArrayHelperThatReadsTheLengthFirst() =>
        Assert.Same(Helper, Resolve(Integers, Helper, Argument, (CilOperation.LoadInt32, null), (CilOperation.LoadNull, null),
            (CilOperation.Nop, null), Argument, Length));

    [Fact]
    public void ResolvesNoOtherArrayImplementation()
    {
        Assert.Null(Resolve(Integers, Implementation, Argument, Length));
        Assert.Null(Resolve(Integers, Helper));
        Assert.Null(Resolve(Integers, Helper, Argument));
        Assert.Null(Resolve(Integers, Helper, Length));
        Assert.Null(Resolve(Integers, Helper, Argument, (CilOperation.Pop, null)));
        Assert.Null(Resolve(Integers, Helper, (CilOperation.LoadInt32, null), Length));
        Assert.Null(Resolve(Integers, Helper, (CilOperation.LoadArgument, new CilOperand.Index(1)), Length));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ExactTargetResolver(null!, new Bodies(null)));
        Assert.Throws<ArgumentNullException>(() => new ExactTargetResolver(new Targets(null), null!));
    }

    private sealed class Targets(MethodInstanceModel? target) : IDispatchTargetResolver
    {
        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) =>
            target is null ? null : new(receiver, target);
    }
}
