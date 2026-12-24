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

// A request can be declined by a method whose own body runs when it is called.
public sealed class DeclinableMethodProverTests
{
    [Theory]
    [InlineData("an ordinary method", true)]
    [InlineData("an intrinsic", false)]
    [InlineData("a native import", false)]
    [InlineData("a JS import", false)]
    [InlineData("a WIT import", false)]
    public void ProvesAMethodWhoseOwnBodyRuns(string kind, bool declinable)
    {
        var method = Blocked(Method(10, "Target"), kind);
        var intrinsics = kind == "an intrinsic" ? new FixtureIntrinsics(method.Definition.Key) : new FixtureIntrinsics();

        Assert.True(declinable == new DeclinableMethodProver(intrinsics).Prove(method), kind);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new DeclinableMethodProver(null!));
        Assert.Throws<ArgumentNullException>(() => new DeclinableMethodProver(new FixtureIntrinsics()).Prove(null!));
    }
}
