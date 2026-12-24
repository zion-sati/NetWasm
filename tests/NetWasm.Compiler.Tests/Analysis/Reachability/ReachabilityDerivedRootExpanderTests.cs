// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class ReachabilityDerivedRootExpanderTests
{
    private readonly ExpansionSession _closure = new();

    // The type facts come last: the others may demand them.
    [Fact]
    public void ExpandsEachKindOfRootAsAStepInOrder()
    {
        var roots = new Roots();

        new ReachabilityDerivedRootExpander(roots, roots, roots, roots).Expand(_closure.Session);

        Assert.Equal(["runtime roots", "runtime", "member roots", "members", "type fact roots", "type facts"], roots.Steps);
    }

    [Fact]
    public void RejectsAMissingSession()
    {
        var roots = new Roots();
        Assert.Throws<ArgumentNullException>(() => new ReachabilityDerivedRootExpander(roots, roots, roots, roots).Expand(null!));
    }

    private sealed class Roots : IRuntimeReachabilityExpander, IMemberReachabilityExpander, ITypeFactsReachabilityExpander,
        IAnalysisStepRecorder
    {
        public List<string> Steps { get; } = [];

        void IRuntimeReachabilityExpander.Expand(ReachabilitySession session) => Steps.Add("runtime");

        void IMemberReachabilityExpander.Expand(ReachabilitySession session) => Steps.Add("members");

        void ITypeFactsReachabilityExpander.Expand(ReachabilitySession session) => Steps.Add("type facts");

        public T Record<T>(string step, Func<T> run)
        {
            Steps.Add(step);
            return run();
        }
    }
}
