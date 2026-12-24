// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class RuntimeReachabilityExpanderFactoryTests
{
    [Fact]
    public void ComposesAnExpanderThatExpandsAnEmptyClosure()
    {
        var closure = new ExpansionSession();
        var collaborators = new Collaborators();

        NetWasm.Compiler.Analysis.Reachability.RuntimeReachabilityExpanderFactory.Create(collaborators, collaborators,
            closure.World, new RootPlanner(RuntimeIntrinsicTypeRootPlan.Empty), collaborators, closure.World, closure.World,
            collaborators, UnrecordedAnalysisSteps.Instance, verifies: true).Expand(closure.Session);

        Assert.NotNull(closure.Session.IntrinsicTypeRoots);
        Assert.Empty(closure.Ledger.ImplicitExceptions);
    }

    private sealed class Collaborators : ISharedObjectDispatchResolver, IObjectDispatchSharing, ISharedArrayTypeOfResolver,
        IObjectArrayDelegateAdapterPlanner
    {
        public MethodInstanceModel? Resolve(MethodInstanceModel declaration) => null;

        public MethodInstanceModel Resolve() => throw new NotSupportedException();

        public bool Shares(int targets) => false;

        public ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan> Plan(IEnumerable<MethodInstanceModel> reachableMethods) =>
            ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>.Empty;
    }
}
