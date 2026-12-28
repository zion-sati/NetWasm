// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class ObjectArrayDelegateAdapterExpanderTests
{
    private readonly ExpansionSession _closure = new();
    private readonly CliTypeIdentity _box;
    private readonly CliTypeIdentity _callback;

    public ObjectArrayDelegateAdapterExpanderTests()
    {
        _box = _closure.World.Define("Test.Box").Identity;
        _callback = _closure.World.Define("Test.Callback").Identity;
    }

    private ObjectArrayDelegateAdapterPlan Adapter(string name, int token, bool supported)
    {
        var factory = Instance(name, _box, token);
        return new(factory, _callback, null, Instance(name + "Target", _box, token + 100), supported);
    }

    private void Reach(MethodInstanceModel method)
    {
        _closure.Ledger.MethodInstances.Add(method.CanonicalName, method);
        _closure.Ledger.MethodInstanceOrder.Add(method);
    }

    [Fact]
    public void AddsTheAdaptersOfTheFactoriesReachedSinceTheLastExpansion()
    {
        var supported = Adapter("Supported", 0x06000001, supported: true);
        var unsupported = Adapter("Unsupported", 0x06000002, supported: false);
        var planner = new Planner(supported, unsupported);
        var expander = new ObjectArrayDelegateAdapterExpander(planner, verifies: true);
        Reach(supported.Factory);
        Reach(unsupported.Factory);

        expander.Expand(_closure.Session);
        expander.Expand(_closure.Session);

        Assert.Equal(2, _closure.Ledger.ObjectArrayDelegateAdapters.Count);
        Assert.Equal(2, _closure.Session.AdapterMethodsRead);
        Assert.Contains(supported.Target.CanonicalName, _closure.Ledger.GeneratedCallees);
        Assert.Contains(unsupported.Target.CanonicalName, _closure.Ledger.GeneratedCallees);
        Assert.Equal([_callback], _closure.Ledger.AllocatedTypes);
        Assert.Same(supported.Target, Assert.Single(_closure.Ledger.CallableMethods).Value);
    }

    // Two runs of the compiler must reach the adapters' targets in the same order (MemberReachabilityExpanderTests).
    [Fact]
    public void AddsTheAdaptersByFactoryName()
    {
        var adapters = Enumerable.Range(0, 20)
            .Select(index => Adapter($"Factory{index:D2}", 0x06000010 + index, supported: true)).ToArray();
        foreach (var adapter in adapters.Reverse()) Reach(adapter.Factory);

        new ObjectArrayDelegateAdapterExpander(new Planner(adapters), verifies: false).Expand(_closure.Session);

        Assert.Equal(adapters.Select(static adapter => adapter.Target), _closure.Ledger.Pending);
    }

    [Fact]
    public void KeepsAnAdapterAlreadyAdded()
    {
        var adapter = Adapter("Supported", 0x06000001, supported: true);
        Reach(adapter.Factory);
        _closure.Ledger.ObjectArrayDelegateAdapters.Add(adapter.Factory.CanonicalName, adapter);

        new ObjectArrayDelegateAdapterExpander(new Planner(adapter), verifies: false).Expand(_closure.Session);

        Assert.Empty(_closure.Ledger.GeneratedCallees);
    }

    [Fact]
    public void RejectsAdaptersThatLackOneAFreshPlanHas()
    {
        var adapter = Adapter("Late", 0x06000001, supported: true);
        Reach(adapter.Factory);
        _closure.Session.AdapterMethodsRead = 1;

        Assert.Throws<InvalidOperationException>(() =>
            new ObjectArrayDelegateAdapterExpander(new Planner(adapter), verifies: true).Expand(_closure.Session));
    }

    [Fact]
    public void RequiresThePlanner() =>
        Assert.Throws<ArgumentNullException>(() => new ObjectArrayDelegateAdapterExpander(null!, verifies: false));

    private sealed class Planner(params ObjectArrayDelegateAdapterPlan[] adapters) : IObjectArrayDelegateAdapterPlanner
    {
        public ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan> Plan(IEnumerable<MethodInstanceModel> reachableMethods) =>
            adapters.Where(adapter => reachableMethods.Contains(adapter.Factory))
                .ToImmutableDictionary(adapter => adapter.Factory.CanonicalName);
    }
}
