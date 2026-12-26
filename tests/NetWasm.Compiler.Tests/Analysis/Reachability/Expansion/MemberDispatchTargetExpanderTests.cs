// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class MemberDispatchTargetExpanderTests
{
    private static readonly MethodInstanceModel Member = Instance("Run", Class("Owner"), 0x06000101);
    private readonly ExpansionSession _closure = new();
    private readonly Methods _methods = new();

    [Fact]
    public void ReachesEachTargetOnceInTheOrderOfTheTypes()
    {
        var (first, last) = (Class("A"), Class("E"));
        var (own, other) = (Instance("Run", first, 0x06000102), Instance("Run", last, 0x06000103));
        _methods.Targets[first] = new(first, own);
        _methods.Targets[Class("D")] = new(first, own);
        _methods.Targets[last] = new(last, other);
        Allocate("E", "D", "B", "A");

        var targets = Expand();

        Assert.Equal([new(first, own), new DispatchTargetModel(last, other)], targets);
        Assert.Equal([own, other], _closure.Ledger.Pending);
        Assert.Contains(own.CanonicalName, _closure.Ledger.GeneratedCallees);
        Assert.Empty(_closure.Ledger.CallableMethods);
        Assert.All(_methods.Resolved, resolved => Assert.Same(Member, resolved));
    }

    [Fact]
    public void RunsAnIntrinsicOfAnObjectsMemberThroughTheSharedBody()
    {
        var shared = Instance("Dispatch", Class("Shared"), 0x06000110);
        var intrinsic = Intrinsic("C");
        _methods.Shared = shared;

        var target = Assert.Single(Expand());

        Assert.Equal(new DispatchTargetModel(Class("C"), shared), target);
        Assert.Equal([shared], _closure.Ledger.Pending);
        Assert.DoesNotContain(intrinsic.CanonicalName, _closure.Ledger.CallableMethods.Keys);
    }

    [Fact]
    public void GivesAnyOtherIntrinsicTheBodyOfADelegateToIt()
    {
        var intrinsic = Intrinsic("C");

        var target = Assert.Single(Expand());

        Assert.Equal(new DispatchTargetModel(Class("C"), intrinsic), target);
        Assert.Same(intrinsic, _closure.Ledger.CallableMethods[intrinsic.CanonicalName]);
        Assert.Equal([intrinsic], _closure.Ledger.Pending);
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Expander().Expand(null!, Member));
        Assert.Throws<ArgumentNullException>(() => Expander().Expand(_closure.Session, null!));
    }

    private MethodInstanceModel Intrinsic(string type)
    {
        var method = Instance("Run", Class(type), 0x06000104);
        _methods.Targets[Class(type)] = new(Class(type), method);
        _methods.WithoutBody.Add(method);
        Allocate(type);
        return method;
    }

    private void Allocate(params string[] names)
    {
        foreach (var name in names) _closure.Ledger.AllocatedTypes.Add(Class(name));
    }

    private ImmutableArray<DispatchTargetModel> Expand() => Expander().Expand(_closure.Session, Member);

    private MemberDispatchTargetExpander Expander() => new(_methods, _methods, _methods);

    private static CliTypeIdentity Class(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: false);

    private sealed class Methods : IDispatchTargetResolver, IDispatchTargetBodyClassifier, ISharedObjectDispatchResolver
    {
        public Dictionary<CliTypeIdentity, DispatchTargetModel> Targets { get; } = [];

        public HashSet<MethodInstanceModel> WithoutBody { get; } = [];

        public MethodInstanceModel? Shared { get; set; }

        public List<MethodInstanceModel> Resolved { get; } = [];

        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Resolved.Add(declaration);
            return Targets.GetValueOrDefault(receiver);
        }

        public bool RunsAsBody(MethodInstanceModel target) => !WithoutBody.Contains(target);

        public MethodInstanceModel? Resolve(MethodInstanceModel declaration) => Shared;
    }
}
