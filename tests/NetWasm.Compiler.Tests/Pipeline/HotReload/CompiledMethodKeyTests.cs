// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class CompiledMethodKeyTests
{
    private static readonly EntityKey Second = new(new("App"), 0x06000002);

    [Fact]
    public void AnInstantiationIsToldFromItsDefinitionByItsName()
    {
        var method = EditedMethodFixtures.Method(0x06000002);
        var generic = EditedMethodFixtures.Instantiation(0x06000002);

        Assert.Equal(new(method.Definition.Key), CompiledMethodKey.Of(method));
        Assert.Equal(new(generic.Definition.Key, generic.CanonicalName), CompiledMethodKey.Of(generic));
        Assert.Equal(CompiledMethodKey.Of(method), new WrittenMethod(method.Definition.Key).Key);
        Assert.Equal(CompiledMethodKey.Of(generic), new WrittenMethod(generic.Definition.Key, generic).Key);
        Assert.Throws<ArgumentNullException>("method", () => CompiledMethodKey.Of(null!));
    }

    [Fact]
    public void TheyAreOrderedByAssemblyTokenAndName()
    {
        CompiledMethodKey[] ordered =
        [
            new(new(new("App"), 0x06000001), "Z"), new(Second), new(Second, "A"), new(Second, "B"), new(new(new("Lib"), 0x06000001)),
        ];

        Assert.Equal(ordered, ordered.Reverse().Order());
        Assert.Equal(0, ordered[2].CompareTo(ordered[2]));
    }
}
