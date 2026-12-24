// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class TypeSwitchReleaserTests
{
    [Fact]
    public void AppliesEveryGroupThatOpensUntilNoneDoes()
    {
        var drain = new DrainSession();
        var analysis = Analyzed(Method("Run")) with
        {
            TypeSwitchGroups = [new TypeSwitchGroup(null!, -1, Instructions(), [], [])],
        };
        var method = new TypeSwitchMethod(analysis);
        var groups = new Groups();
        var writer = new Writer();
        var paths = new Paths();

        new TypeSwitchReleaser(new Openings([(method, 0)], [(method, 0)]), groups, writer, paths).Release(drain.Session);

        Assert.Equal(2, groups.Applied);
        Assert.Equal(2, writer.Writes);
        Assert.Equal([analysis.Method, analysis.Method], paths.Methods);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchReleaser(null!, new Groups(), new Writer(), new Paths()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchReleaser(new Openings(), null!, new Writer(), new Paths()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchReleaser(new Openings(), new Groups(), null!, new Paths()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchReleaser(new Openings(), new Groups(), new Writer(), null!));
    }

    private sealed class Openings(params (TypeSwitchMethod, int)[][] batches) : ITypeSwitchOpenings
    {
        private int _taken;

        public ImmutableArray<(TypeSwitchMethod Method, int Group)> Take(TypeSwitchLedger switches, RuntimeTypeFactReads reads) =>
            _taken < batches.Length ? [.. batches[_taken++]] : [];
    }

    private sealed class Groups : ITypeSwitchGroupApplier
    {
        public int Applied { get; private set; }

        public void Apply(ReachabilitySession session, TypeSwitchMethod method, int group) => Applied++;
    }

    private sealed class Writer : IManagedCallSiteLedgerWriter
    {
        public int Writes { get; private set; }

        public void Write(ReachabilityLedger ledger, ImmutableArray<ManagedCallSite> callSites) => Writes++;
    }
}
