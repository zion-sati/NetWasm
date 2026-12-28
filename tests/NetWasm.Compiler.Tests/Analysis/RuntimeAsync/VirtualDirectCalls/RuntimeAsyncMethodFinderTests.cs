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

// A method of RuntimeAsync, found once.
public sealed class RuntimeAsyncMethodFinderTests
{
    private readonly FixtureRuntime _runtime = new();

    [Theory]
    [InlineData("DeclineDirect")]
    [InlineData("CallDirectVirtual")]
    public void FindsTheMethodOnRuntimeAsync(string name)
    {
        var method = new RuntimeAsyncMethodFinder(_runtime, _runtime, name).Find();

        Assert.Equal(name, method.Definition.Name);
        Assert.Equal("System.Runtime.CompilerServices.RuntimeAsync", method.DeclaringType.FullName);
        Assert.Empty(method.MethodArguments);
    }

    [Fact]
    public void FindsItOnceForAllTheCalls()
    {
        var finder = new RuntimeAsyncMethodFinder(_runtime, _runtime, "DeclineDirect");

        Assert.Same(finder.Find(), finder.Find());
        Assert.Equal(1, _runtime.FindTypeCalls);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncMethodFinder(null!, _runtime, "DeclineDirect"));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncMethodFinder(_runtime, null!, "DeclineDirect"));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncMethodFinder(_runtime, _runtime, null!));
    }
}
