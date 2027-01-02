// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.Barebones;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class SharedObjectCallClassifierTests
{
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly MethodInstanceModel Declaration = BarebonesFixtures.Method(1, "ToString", Reference);
    private static readonly MethodInstanceModel Body = BarebonesFixtures.Method(2, "DispatchToString", Reference);

    private static DispatchDeclaration Call(string caller = "prints", CilOperation operation = CilOperation.CallVirtual, CliTypeIdentity? bound = null) =>
        new(caller, 0, Declaration, operation, bound);

    private static bool Shares(DispatchDeclaration call, int targets = 32, MethodInstanceModel? body = null, ObjectDispatchPolicy policy = ObjectDispatchPolicy.Shared) =>
        new SharedObjectCallClassifier(new ObjectDispatchSharing(policy)).Shares(call,
            [.. Enumerable.Repeat(new DispatchTargetModel(Reference, Declaration), targets)], body ?? Body);

    [Fact]
    public void AnUnboundedVirtualCallWithEnoughTargetsCallsTheSharedBody()
    {
        Assert.True(Shares(Call()));
        Assert.False(Shares(Call(), targets: 31));
        Assert.False(Shares(Call(bound: Reference)));
        Assert.False(Shares(Call(operation: CilOperation.LoadVirtualFunction)));
    }

    // The body dispatches: calling itself, it would never end.
    [Fact]
    public void TheSharedBodyDispatches() => Assert.False(Shares(Call(Body.CanonicalName)));

    // Every call does in a program a patch may add types to, one that reaches no receiver too.
    [Fact]
    public void EveryCallOfAnOpenProgramCallsTheSharedBody() => Assert.True(Shares(Call(), targets: 0, policy: ObjectDispatchPolicy.AlwaysShared));

    [Fact]
    public void ACallWithNoSharedBodyOrNoTargetsKnownDispatches()
    {
        var calls = new SharedObjectCallClassifier(new ObjectDispatchSharing(ObjectDispatchPolicy.AlwaysShared));

        Assert.False(calls.Shares(Call(), [], null));
        Assert.False(calls.Shares(Call(), default, Body));
    }

    [Fact]
    public void NeedsItsArguments()
    {
        Assert.Throws<ArgumentNullException>("sharing", static () => new SharedObjectCallClassifier(null!));
        Assert.Throws<ArgumentNullException>("call", static () =>
            new SharedObjectCallClassifier(new ObjectDispatchSharing(ObjectDispatchPolicy.Shared)).Shares(null!, [], null));
    }
}
