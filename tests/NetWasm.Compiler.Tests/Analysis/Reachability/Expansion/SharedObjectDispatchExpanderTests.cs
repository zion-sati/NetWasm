// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class SharedObjectDispatchExpanderTests
{
    private readonly ExpansionSession _closure = new();
    private readonly MethodInstanceModel _declaration;
    private readonly MethodInstanceModel _helper;
    private readonly CliTypeIdentity _object;

    public SharedObjectDispatchExpanderTests()
    {
        _object = _closure.World.Define("System.Object", 0, "Helper").Identity;
        _declaration = Instance("ToString", _object, 0x06000100);
        _helper = _closure.World.ResolveMethodInstance(Assembly, 0x06000001, "Helper", 0);
    }

    private void Site(string key, CilOperation operation = CilOperation.CallVirtual, CliTypeIdentity? bound = null,
        MethodInstanceModel? declaration = null)
    {
        var method = declaration ?? _declaration;
        _closure.Ledger.DispatchDeclarations.Add(key, new(key, 0, method, operation, bound));
        _closure.Ledger.DispatchTargets[new DispatchSlot(operation, method.CanonicalName)] = new() { ["r"] = new(_object, method) };
    }

    private Resolver Expand(bool shares, MethodInstanceModel? helper)
    {
        var resolver = new Resolver(helper);
        new SharedObjectDispatchExpander(resolver, new Sharing(shares)).Expand(_closure.Session);
        return resolver;
    }

    [Fact]
    public void ReachesTheSharedBodyOnceForADeclarationAtEnoughTargets()
    {
        Site("a");
        Site("b");

        var resolver = Expand(shares: true, _helper);
        Expand(shares: true, _helper);

        Assert.Equal(1, resolver.Calls);
        Assert.Same(_helper, Assert.Single(_closure.Ledger.SharedObjectDispatch).Value);
        Assert.Contains(_helper.CanonicalName, _closure.Ledger.GeneratedCallees);
    }

    [Fact]
    public void LeavesASiteThatIsNotASharedVirtualCall()
    {
        Site("call", CilOperation.Call);
        Site("bounded", bound: _object);
        _closure.Ledger.DispatchDeclarations.Add("untargeted", new("untargeted", 0, Instance("Other", _object, 0x06000101),
            CilOperation.CallVirtual));

        Assert.Equal(0, Expand(shares: true, _helper).Calls);
    }

    [Fact]
    public void LeavesADeclarationWithTooFewTargetsOrNoSharedBody()
    {
        Site("a");

        Assert.Equal(0, Expand(shares: false, _helper).Calls);
        Assert.Equal(1, Expand(shares: true, null).Calls);
        Assert.Empty(_closure.Ledger.SharedObjectDispatch);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new SharedObjectDispatchExpander(null!, new Sharing(true)));
        Assert.Throws<ArgumentNullException>(() => new SharedObjectDispatchExpander(new Resolver(null), null!));
    }

    private sealed class Resolver(MethodInstanceModel? helper) : ISharedObjectDispatchResolver
    {
        public int Calls { get; private set; }

        public MethodInstanceModel? Resolve(MethodInstanceModel declaration)
        {
            Calls++;
            return helper;
        }
    }

    private sealed class Sharing(bool shares) : IObjectDispatchSharing
    {
        public bool Shares(int targets) => shares;
    }
}
