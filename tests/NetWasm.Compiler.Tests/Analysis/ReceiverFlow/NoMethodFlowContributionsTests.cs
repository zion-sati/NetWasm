// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A preset the early cutoff does not serve keeps each method's contribution as it is: the program comes back unchanged.
public sealed class NoMethodFlowContributionsTests
{
    [Fact]
    public void ItReturnsTheProgramItIsGiven()
    {
        var program = new ReachableProgram(null, ProgramCollections.EmptyDictionary<EntityKey, NetWasm.Compiler.ControlFlow.ManagedMethodBody>(),
            [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
        var recorder = new NoMethodFlowContributions();

        Assert.Same(program, recorder.Record(program));
        Assert.Throws<ArgumentNullException>(() => recorder.Record(null!));
    }
}
