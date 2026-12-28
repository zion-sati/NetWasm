// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// A method that is not lowered declines the request as its first instruction.
public sealed class DeclineCallInserterTests
{
    private readonly FixtureRuntime _runtime = new();

    [Fact]
    public void PutsTheDeclineCallBeforeTheFirstInstruction()
    {
        var body = Managed(Method(10, "Target"), Nop(), Return()).Body;

        var inserted = new DeclineCallInserter(new Decline(_runtime.Get("DeclineDirect"))).Insert(body);

        Assert.Equal(["DeclineDirect", "nop", "ret"], inserted.Instructions.Select(Describe));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new DeclineCallInserter(null!));
        Assert.Throws<ArgumentNullException>(() => new DeclineCallInserter(new Decline(_runtime.Get("DeclineDirect"))).Insert(null!));
    }

    private sealed class Decline(MethodInstanceModel method) : IRuntimeAsyncMethodFinder
    {
        public MethodInstanceModel Find() => method;
    }
}
