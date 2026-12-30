// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class ArrayMethodResolverTests
{
    private static readonly MethodInstanceModel Declaration = Method(Base, isVirtual: true);

    [Fact]
    public void AnArraysCallRunsTheFinalMethodOfItsBaseClass()
    {
        var implementation = Final(Method(Derived, isVirtual: true, token: 2));

        Assert.Same(implementation, Resolve(Integers, implementation));
        // Another class has its own rule for a direct call.
        Assert.Null(Resolve(Derived, implementation));
    }

    // One that a class could override, a helper that takes the array as an argument, one without a body, and the method the call names.
    [Fact]
    public void NoOtherMethodIsNamed()
    {
        Assert.Null(Resolve(Integers, null));
        Assert.Null(Resolve(Integers, Method(Derived, isVirtual: true, token: 2)));
        Assert.Null(Resolve(Integers, Final(Method(Derived, isStatic: true, token: 2))));
        Assert.Null(Resolve(Integers, Final(Method(Derived, isVirtual: true, body: false, token: 2))));
        Assert.Null(Resolve(Integers, Final(Declaration)));
    }

    [Fact]
    public void EverythingIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayMethodResolver(null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayMethodResolver(new Targets(null)).Resolve(null!, Integers));
        Assert.Throws<ArgumentNullException>(() => new ArrayMethodResolver(new Targets(null)).Resolve(Declaration, null!));
    }

    private static MethodInstanceModel? Resolve(CliTypeIdentity receiver, MethodInstanceModel? target) =>
        new ArrayMethodResolver(new Targets(target)).Resolve(Declaration, receiver);

    private static MethodInstanceModel Final(MethodInstanceModel method) => method with { Definition = method.Definition with { IsFinal = true } };

    private sealed class Targets(MethodInstanceModel? target) : IDispatchTargetResolver
    {
        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) =>
            target is null ? null : new(receiver, target);
    }
}
