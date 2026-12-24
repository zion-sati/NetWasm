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

// RuntimeAsync.DeclineDirect, found once.
public sealed class DeclineMethodFinderTests
{
    private readonly FixtureRuntime _runtime = new();

    [Fact]
    public void FindsDeclineDirectOnRuntimeAsync()
    {
        var method = new DeclineMethodFinder(_runtime, _runtime).Find();

        Assert.Equal("DeclineDirect", method.Definition.Name);
        Assert.Equal("System.Runtime.CompilerServices.RuntimeAsync", method.DeclaringType.FullName);
        Assert.Empty(method.MethodArguments);
    }

    [Fact]
    public void FindsItOnceForAllTheCalls()
    {
        var finder = new DeclineMethodFinder(_runtime, _runtime);

        Assert.Same(finder.Find(), finder.Find());
        Assert.Equal(1, _runtime.FindTypeCalls);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new DeclineMethodFinder(null!, _runtime));
        Assert.Throws<ArgumentNullException>(() => new DeclineMethodFinder(_runtime, null!));
    }
}
