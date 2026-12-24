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

// The RuntimeAsync helper of another name that takes the same awaited type, with the helper's type arguments.
public sealed class AwaitHelperSiblingFinderTests
{
    private readonly FixtureRuntime _runtime = new();

    [Fact]
    public void FindsTheSiblingForATaskTakenByAddress()
    {
        var sibling = Finder().Find(_runtime.Get("VirtualDone"), "IsCompletedAt");

        Assert.Equal("IsCompletedAt", sibling.Definition.Name);
        Assert.Equal(0, sibling.Definition.GenericArity);
        Assert.Empty(sibling.MethodArguments);
        Assert.Equal(RuntimeType, sibling.DeclaringType);
    }

    [Fact]
    public void FindsTheSiblingForATaskOfAValueWithItsTypeArgument()
    {
        var sibling = Finder().Find(_runtime.Get("VirtualDone", withResult: true), "GetResultAt");

        Assert.Equal("GetResultAt", sibling.Definition.Name);
        Assert.Equal(1, sibling.Definition.GenericArity);
        Assert.Equal([IntegerType], sibling.MethodArguments);
        Assert.Equal(IntegerType, sibling.Signature.ReturnSignatureType);
    }

    // SuspendOn is defined for a task and for a frame: the one taking the awaited type is chosen.
    [Fact]
    public void ChoosesTheHelperTakingTheSameAwaitedType()
    {
        var sibling = Finder().Find(_runtime.Get("SuspendVirtual"), "SuspendOn");

        Assert.Equal("System.Threading.Tasks.Task", sibling.Definition.Signature.ParameterSignatureTypes[0].FullName);
    }

    [Fact]
    public void AMissingSiblingFailsLoudly()
    {
        var error = Assert.Throws<CompilerException>(() => Finder().Find(_runtime.Get("VirtualDone"), "NoSuchHelper"));

        Assert.Contains("NoSuchHelper", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finder = Finder();

        Assert.Throws<ArgumentNullException>(() => new AwaitHelperSiblingFinder(null!, _runtime));
        Assert.Throws<ArgumentNullException>(() => new AwaitHelperSiblingFinder(_runtime, null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, "IsCompletedAt"));
        Assert.Throws<ArgumentNullException>(() => finder.Find(_runtime.Get("VirtualDone"), null!));
    }

    private AwaitHelperSiblingFinder Finder() => new(_runtime, _runtime);
}
