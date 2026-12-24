// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Tests.Catalogs;

using static WitCatalogShapes;

public sealed class WitInterfaceFunctionBuilderTests
{
    private static readonly WitDocument Document = new([], [], [], [], "{}");

    private readonly IWitInterfaceFunctionBuilder _builder = Assert.IsAssignableFrom<IWitInterfaceFunctionBuilder>(
        new WitInterfaceFunctionBuilder(new WitTypeIdentityFormatter(new WitInterfaceSpecifierFormatter())));

    [Fact]
    public void BuildsTheFunctionsByNameWithTheirParameterAndResultTypes()
    {
        var definition = Interface(0, "api",
            Function("z-last", [new("value", new WitTypeReference.Primitive("string"))], null),
            Function("a-first", [], new WitTypeReference.Primitive("u32")));

        Assert.Collection(_builder.Build(Document, definition, "wasi:test/api@1.2.3"),
            function =>
            {
                Assert.Equal("wasi:test/api@1.2.3", function.Interface);
                Assert.Equal("a-first", function.Name);
                Assert.Empty(function.Parameters);
                Assert.Equal(["u32"], function.Results);
            },
            function =>
            {
                Assert.Equal("z-last", function.Name);
                Assert.Equal(["string"], function.Parameters);
                Assert.Empty(function.Results);
            });
    }

    [Fact]
    public void AnInterfaceWithoutFunctionsHasNone()
    {
        Assert.Empty(_builder.Build(Document, Interface(0, "api"), "module"));
    }

    [Fact]
    public void RejectsAnInventoryItDoesNotUnderstand()
    {
        WitInterface[] invalid =
        [
            InterfaceWithFunctions(default),
            InterfaceWithFunctions([null!]),
            Interface(0, "api", Function(" ", [], null)),
            Interface(0, "api", Function("run", [], null), Function("run", [], null)),
            Interface(0, "api", Function("run", default, null)),
            Interface(0, "api", Function("run", [null!], null)),
            Interface(0, "api", Function("run", [new("value", null!)], null)),
        ];

        foreach (var definition in invalid)
        {
            AssertContractFailure(() => _builder.Build(Document, definition, "module"));
        }
    }

    [Fact]
    public void ATypeFormatterIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new WitInterfaceFunctionBuilder(null!));
    }
}
