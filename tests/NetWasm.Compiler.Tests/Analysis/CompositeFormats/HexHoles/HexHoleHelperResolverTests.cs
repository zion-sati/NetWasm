// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

public sealed class HexHoleHelperResolverTests
{
    private readonly HexHoleHelpers _helpers = new();

    [Fact]
    public void EachHandlerHasItsHelperWithAndWithoutAnAlignment()
    {
        var resolver = Resolver();

        Assert.Equal("AppendDefault", Resolve(resolver, HandlerCode.DefaultHandler, 2));
        Assert.Equal("AppendDefaultAligned", Resolve(resolver, HandlerCode.DefaultHandler, 3));
        Assert.Equal("AppendBuilder", Resolve(resolver, HandlerCode.BuilderHandler, 2));
        Assert.Equal("AppendBuilderAligned", Resolve(resolver, HandlerCode.BuilderHandler, 3));
    }

    // Instantiated over the hole's type, and looked up once.
    [Fact]
    public void AHelperIsFoundOnce()
    {
        var resolver = Resolver();
        Resolve(resolver, HandlerCode.DefaultHandler, 2);
        Resolve(resolver, HandlerCode.DefaultHandler, 2);

        Assert.Equal(1, _helpers.Lookups);
    }

    private static string Resolve(HexHoleHelperResolver resolver, CliTypeIdentity handler, int parameters)
    {
        var helper = resolver.Resolve(new(HandlerCode.Method("AppendFormatted", handler, [HandlerCode.Int]), parameters));
        Assert.Equal([HandlerCode.Int], helper.MethodArguments);
        return helper.Definition.Name;
    }

    private HexHoleHelperResolver Resolver() => new(_helpers, _helpers, _helpers, _helpers);
}
