// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// The reducer composed of its actors gives a target that is not lowered its declining start.
public sealed class VirtualDirectCallProgramReducerFactoryTests
{
    private readonly FixtureRuntime _runtime = new();

    [Fact]
    public void TheComposedReducerMakesAnOrdinaryTargetDecline()
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var ordinary = Method(11, "Ordinary");
        var declaration = Method(13, "Declared");
        var caller = Caller(_runtime, 20, declaration, Await(_runtime, "SuspendVirtual"));
        var reducer = VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, new FixtureDelegates(), new FixtureIntrinsics(),
            UnrecordedProgramFacts.Instance);

        var result = reducer.Reduce(Program([caller, Managed(lowered), Managed(ordinary)], Site(caller, declaration, lowered, ordinary)),
            ReachabilityRoots.Empty);

        var rewritten = Assert.Single(result);
        Assert.Equal(ordinary.CanonicalName, rewritten.Key);
        Assert.Equal("DeclineDirect", Called(rewritten.Value.Instructions[0]));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var delegates = new FixtureDelegates();
        var intrinsics = new FixtureIntrinsics();
        var facts = UnrecordedProgramFacts.Instance;

        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(null!, _runtime, delegates, intrinsics, facts));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, null!, delegates, intrinsics, facts));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, null!, intrinsics, facts));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, delegates, null!, facts));
        Assert.Throws<ArgumentNullException>(() => VirtualDirectCallProgramReducerFactory.Create(_runtime, _runtime, delegates, intrinsics, null!));
    }
}
