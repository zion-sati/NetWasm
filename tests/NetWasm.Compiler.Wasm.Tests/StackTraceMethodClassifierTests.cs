// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StackTraceMethodClassifierTests
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly EntityKey Body = new(App, 0x06000002);
    private static readonly MethodDefinitionModel Method = new(new(App, 0x06000001), new(App, 0x02000001), "Run", true,
        MethodSignatureModel.Create(CliValueKind.Void), 1);

    [Fact]
    public void AMethodIsShownUnlessItHasNoFrameOfItsOwn()
    {
        Assert.True(IsShown(Method));
        Assert.False(IsShown(Method with { IsStackTraceHidden = true }));
        Assert.False(IsShown(Method with { IsAggressiveInlining = true }));
        Assert.False(IsShown(Method with { LoopTwinOf = Body }));
    }

    // The body's frame stands for the method where the compile has one.
    [Fact]
    public void ARuntimeAsyncMethodsEntryIsShownOnlyWithoutItsBody()
    {
        Assert.True(IsShown(Method with { RuntimeAsyncBody = Body }));
        Assert.False(IsShown(Method with { RuntimeAsyncBody = Body }, Body));
    }

    [Fact]
    public void NeedsTheMethodAndTheCompiledOnes()
    {
        Assert.Throws<ArgumentNullException>("method", () => new StackTraceMethodClassifier().IsShown(null!, ImmutableHashSet<EntityKey>.Empty));
        Assert.Throws<ArgumentNullException>("compiled", () => new StackTraceMethodClassifier().IsShown(Method, null!));
    }

    private static bool IsShown(MethodDefinitionModel method, params EntityKey[] compiled) =>
        new StackTraceMethodClassifier().IsShown(method, compiled.ToImmutableHashSet());
}
