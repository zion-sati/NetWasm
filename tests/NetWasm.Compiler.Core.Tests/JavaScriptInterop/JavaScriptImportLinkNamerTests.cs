// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.JavaScriptInterop;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptImportLinkNamerTests
{
    private readonly JavaScriptImportLinkNamer _namer = new JavaScriptImportLinkNamer();

    [Fact]
    public void AFunctionThatOneMethodImportsKeepsItsName() =>
        Assert.Equal(["read", "read", "console.log"],
            Names([Import(1, "read", "a.js"), Import(2, "read", "b.js"), Import(3, "console.log", null)]));

    [Fact]
    public void MethodsThatImportTheSameFunctionGetOrdinals() =>
        Assert.Equal(["log", "log#1", "log#2", "log"],
            Names([Import(1, "log", "a.js"), Import(2, "log", "a.js"), Import(3, "log", "a.js", "Library"), Import(4, "log", null)]));

    [Fact]
    public void AFunctionWhoseNameLooksLikeAnOrdinalStaysApart()
    {
        Assert.Equal(["f#1", "f", "f#2", "f#1#1"],
            Names([Import(1, "f#1", "a.js"), Import(2, "f", "a.js"), Import(3, "f", "a.js"), Import(4, "f#1", "a.js")]));
        Assert.Equal(["f", "f#1", "f#1#1"],
            Names([Import(1, "f", "a.js"), Import(2, "f", "a.js"), Import(3, "f#1", "a.js")]));
    }

    [Fact]
    public void AFunctionTheHostSuppliesUnchangedKeepsItsName() =>
        Assert.Equal(["log#1", "log#2", "read", "log"],
            Names([Import(1, "log", "a.js"), Import(2, "log", "a.js"), Import(3, "read", "a.js"), Import(4, "log", "b.js")],
                new HostImportIdentity("a.js", "log")));

    [Fact]
    public void AMissingListIsRejected()
    {
        Assert.Empty(_namer.Name([], []));
        Assert.Throws<ArgumentNullException>("methods", () => _namer.Name(default, []));
        Assert.Throws<ArgumentNullException>("unchanged", () => _namer.Name([], null!));
    }

    private IEnumerable<string> Names(ImmutableArray<MethodDefinitionModel> methods, params HostImportIdentity[] unchanged)
    {
        var names = _namer.Name(methods, unchanged);
        return methods.Select(method => names[method.Key]);
    }

    private static MethodDefinitionModel Import(int token, string function, string? module, string assembly = "App") => new(
        new(new(assembly), 0x06000000 + token), new(new(assembly), 0x02000001), "Method" + token, true,
        MethodSignatureModel.Create(CliValueKind.Void), 0)
    {
        JSImport = new(function, module),
    };
}
