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

    [Theory]
    [InlineData("AsyncTaskMethodBuilder", "Task")]
    [InlineData("AsyncTaskMethodBuilder`1", "Task`1")]
    [InlineData("AsyncValueTaskMethodBuilder", "ValueTask")]
    [InlineData("AsyncValueTaskMethodBuilder`1", "ValueTask`1")]
    [InlineData("PoolingAsyncValueTaskMethodBuilder", null)]
    [InlineData("AsyncVoidMethodBuilder", null)]
    public void ABuilderMakesOneKindOfTask(string builder, string? task)
    {
        string[] tasks = ["Task", "Task`1", "ValueTask", "ValueTask`1"];

        Assert.Equal(task is null ? [] : [task], tasks.Where(name => AsyncMethodBuilders.MakesTask(
            Type("System.Runtime.CompilerServices", builder), Type("System.Threading.Tasks", name))));
        Assert.False(AsyncMethodBuilders.MakesTask(Type("System.Runtime.CompilerServices", builder), Type("System", "Void")));
        Assert.False(AsyncMethodBuilders.MakesTask(Type("System.Runtime.CompilerServices", builder), CliTypeIdentity.GenericParameter(method: true, 0)));

        static CliTypeIdentity Type(string typeNamespace, string name)
        {
            var type = CliTypeIdentity.Named(new("System.Private.CoreLib"), typeNamespace, name, true);
            return name.EndsWith("`1", StringComparison.Ordinal) ? CliTypeIdentity.GenericInstantiation(type, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]) : type;
        }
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
