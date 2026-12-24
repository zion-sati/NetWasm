// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeSwitchGroupApplierTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    private readonly ExpansionSession _closure = new();
    private readonly AppliedFacts _facts = new();

    [Fact]
    public void AddsWhatTheGroupHeldBackAndFilesTheGroupsInIt()
    {
        var failure = _closure.World.Define("System.InvalidCastException");
        _closure.World.Define(RuntimeExceptionGetters.TypeName, 0, "GetInvalidCastException");
        var caught = new EntityKey(failure.Key.Assembly, 0x02000077);
        var group = Group(X) with
        {
            Exceptions = [new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException")],
            Regions =
            [
                new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, caught, null),
                new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null),
            ],
            RequiredTypes = [Y],
        };
        var analysis = MethodAnalysis(group, Group(Y, parent: 0), Group(Y));
        var method = new TypeSwitchMethod(analysis);

        new TypeSwitchGroupApplier(_facts, _facts).Apply(_closure.Session, method, 0);

        var ledger = _closure.Ledger;
        Assert.Equal([true, false, false], method.Open);
        Assert.Equal([ManagedExceptionKind.InvalidCast], ledger.ImplicitExceptions);
        Assert.Contains(caught, ledger.Types);
        Assert.Equal(2, _facts.Applied.Count);
        Assert.Equal(group.Regions, _facts.Applied[0]);
        Assert.Same(group.Instructions, _facts.Applied[1]);
        Assert.Equal([Y], ledger.RequiredTypes);
        Assert.Equal([(method, 1)], ledger.TypeSwitches.Waiting[Y]);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var applier = new TypeSwitchGroupApplier(_facts, _facts);
        Assert.Throws<ArgumentNullException>(() => applier.Apply(null!, new TypeSwitchMethod(MethodAnalysis(Group(X))), 0));
        Assert.Throws<ArgumentNullException>(() => applier.Apply(_closure.Session, null!, 0));
    }
}
