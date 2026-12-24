// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

public sealed class AsyncMethodBuildersTests
{
    [Fact]
    public void OnlyTheTaskBuildersAreTaken()
    {
        static CliTypeIdentity Builder(string name) =>
            CliTypeIdentity.Named(new("System.Private.CoreLib"), "System.Runtime.CompilerServices", name, true);

        Assert.True(AsyncMethodBuilders.TakesBuilder(Builder("AsyncTaskMethodBuilder")));
        Assert.True(AsyncMethodBuilders.TakesBuilder(
            CliTypeIdentity.GenericInstantiation(Builder("AsyncTaskMethodBuilder`1"), [CliTypeIdentity.FromStackKind(CliValueKind.I4)])));
        Assert.False(AsyncMethodBuilders.TakesBuilder(Builder("PoolingAsyncValueTaskMethodBuilder")));
        Assert.False(AsyncMethodBuilders.TakesBuilder(CliTypeIdentity.GenericParameter(method: false, 0)));
        Assert.False(AsyncMethodBuilders.TakesBuilder(CliTypeIdentity.SzArray(Builder("AsyncTaskMethodBuilder"))));
    }

    [Fact]
    public void OnlyTheAsyncIteratorBuilderIsAnIterators()
    {
        static CliTypeIdentity Builder(string name) =>
            CliTypeIdentity.Named(new("System.Private.CoreLib"), "System.Runtime.CompilerServices", name, true);

        Assert.True(AsyncMethodBuilders.TakesIteratorBuilder(Builder("AsyncIteratorMethodBuilder")));
        Assert.False(AsyncMethodBuilders.TakesIteratorBuilder(Builder("AsyncTaskMethodBuilder")));
    }
}
