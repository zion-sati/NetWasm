// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class PendingDispatchResolverTests
{
    private static readonly MethodInstanceModel Declaration = Method("Declared");
    private static readonly MethodInstanceModel Target = Method("Target");
    private static readonly MethodInstanceModel Invoke = Method("Invoke", Callback);
    private static readonly DispatchSlot Slot = new(CilOperation.CallVirtual, "Declared");
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Test", "Other", isValueType: false);

    private static DrainSession Queued(CilOperation operation, params CliTypeIdentity[] receivers)
    {
        var drain = new DrainSession { Handled = static _ => true };
        foreach (var receiver in receivers)
        {
            drain.Ledger.PendingDispatches.Enqueue((Slot, new("c", 0, Declaration, operation), receiver));
        }
        return drain;
    }

    private static DispatchResolutionCount Resolve(DrainSession drain, MethodInstanceModel? target,
        AskedStructComparisons? comparisons = null) =>
        new PendingDispatchResolver(new Taker(), new Targets(target), comparisons ?? new()).Resolve(drain.Session);

    [Fact]
    public void VisitsTheTargetEachReceiverReaches()
    {
        var drain = Queued(CilOperation.CallVirtual, Box, Other);
        var path = ImmutableStack<CompilerDependencyStep>.Empty.Push(new(default!, CompilerDependencyKind.MethodDependency));
        drain.Ledger.DispatchDependencyPaths[Slot] = path;

        Assert.Equal(new(2, 2), Resolve(drain, Target));
        Assert.Equal(2, drain.Ledger.DispatchTargets[Slot].Count);
        Assert.Same(Target, Assert.Single(drain.Ledger.Pending));
        Assert.Same(path, drain.Ledger.MethodDependencyPaths[Target.CanonicalName]);
        Assert.Empty(drain.Session.CurrentDependencyPath);
        Assert.Null(drain.Session.CurrentReceiver);
    }

    [Fact]
    public void AsksForWhatEachTargetComparesOfItsReceiver()
    {
        var comparisons = new AskedStructComparisons();

        Resolve(Queued(CilOperation.CallVirtual, Box, Other), Target, comparisons);

        Assert.Equal([(Target, Box), (Target, Other)], comparisons.Asked);
    }

    [Fact]
    public void SkipsAReceiverWithoutATarget()
    {
        var drain = Queued(CilOperation.CallVirtual, Box);

        Assert.Equal(new(1, 0), Resolve(drain, null));
        Assert.Empty(drain.Ledger.DispatchTargets);
    }

    [Fact]
    public void DispatchesANonVirtualCallOnlyToTheMethodItNames()
    {
        var drain = Queued(CilOperation.Call, Box);

        Assert.Equal(new(1, 1), new PendingDispatchResolver(new Taker(), new DeclarationTargetResolver(new NoOverride()), new AskedStructComparisons()).Resolve(drain.Session));
        Assert.Same(Declaration, Assert.Single(drain.Ledger.Pending));
    }

    [Fact]
    public void LeavesADelegatesInvokeToItsHelper()
    {
        var drain = Queued(CilOperation.CallVirtual, Callback);

        Resolve(drain, Invoke);

        Assert.Empty(drain.Ledger.Pending);
        Assert.Contains(Invoke.Definition.DeclaringType, drain.Ledger.Types);
    }

    [Fact]
    public void MakesALoadedFunctionCallable()
    {
        var drain = Queued(CilOperation.LoadVirtualFunction, Box);

        Resolve(drain, Target);

        Assert.Same(Target, Assert.Single(drain.Ledger.CallableMethods).Value);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PendingDispatchResolver(null!, new Targets(null), new AskedStructComparisons()));
        Assert.Throws<ArgumentNullException>(() => new PendingDispatchResolver(new Taker(), null!, new AskedStructComparisons()));
        Assert.Throws<ArgumentNullException>(() => new PendingDispatchResolver(new Taker(), new Targets(null), null!));
    }

    private sealed class NoOverride : IDispatchTargetResolver
    {
        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) => null;
    }

    private sealed class Targets(MethodInstanceModel? target) : IDeclarationTargetResolver
    {
        public DispatchTargetModel? Resolve(DispatchDeclaration declaration, CliTypeIdentity receiver) =>
            target is null ? null : new(receiver, target);
    }
}
