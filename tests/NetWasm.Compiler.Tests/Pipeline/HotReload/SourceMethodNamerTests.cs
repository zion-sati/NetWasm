// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class SourceMethodNamerTests
{
    [Theory]
    [InlineData("Shop.Cart", "Load", "Shop.Cart.Load")]
    [InlineData("Shop.Cart/<Items>d__3", "MoveNext", "Shop.Cart.Items")]
    [InlineData("Shop.Cart+<Items>d__3`1", "MoveNext", "Shop.Cart.Items")]
    [InlineData("Shop.Cart/<>c__DisplayClass0_0", "<Run>b__0", "Shop.Cart/<>c__DisplayClass0_0.<Run>b__0")]
    public void NamesTheMethodTheSourceHas(string type, string name, string expected)
    {
        var method = EditedMethodFixtures.Method(1);

        Assert.Equal(expected, new SourceMethodNamer().Name(method with
        {
            Definition = method.Definition with { Name = name },
            DeclaringType = CliTypeIdentity.Named(EditedMethodFixtures.App, "", type, false),
        }));
    }

    [Fact]
    public void RequiresAMethod() => Assert.Throws<ArgumentNullException>(() => new SourceMethodNamer().Name(null!));
}
