// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.JavaScriptInterop;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class JavaScriptImportNamerTests
{
    private readonly JavaScriptImportNamer _namer = new JavaScriptImportNamer();

    [Fact]
    public void AnImportIsNamedAfterItsModuleAndFunction()
    {
        var fetch = Import(5, "fetch", "app.js");
        var log = Import(6, "console.log", null);

        var names = _namer.Name([fetch, log]);

        Assert.Equal("0.app.js#fetch", names[fetch.Key]);
        Assert.Equal("0.console.log", names[log.Key]);
    }

    [Fact]
    public void AnUnrelatedMethodThatShiftsTheTokensChangesNoName()
    {
        var before = _namer.Name([Import(5, "fetch", "app.js"), Import(6, "fetch", "app.js")]);
        var after = _namer.Name([Import(9, "fetch", "app.js"), Import(8, "fetch", "app.js")]);

        Assert.Equal(before[Key(5)], after[Key(8)]);
        Assert.Equal(before[Key(6)], after[Key(9)]);
    }

    [Fact]
    public void MethodsThatImportTheSameFunctionCountUpInDeclarationOrder()
    {
        var other = Import(1, "fetch", "app.js", "Zeta");

        var names = _namer.Name([other, Import(7, "fetch", "app.js"), Import(3, "fetch", "app.js")]);

        Assert.Equal("0.app.js#fetch", names[Key(3)]);
        Assert.Equal("1.app.js#fetch", names[Key(7)]);
        Assert.Equal("2.app.js#fetch", names[other.Key]);
    }

    [Fact]
    public void TheSameFunctionOfTwoModulesHasTwoNames()
    {
        var names = _namer.Name([Import(1, "read", "a.js"), Import(2, "read", "b.js"), Import(3, "read", null)]);

        Assert.Equal(["0.a.js#read", "0.b.js#read", "0.read"], names.Values.Order(StringComparer.Ordinal));
    }

    // The text around the separator can be split in two ways, and a function's own name can look like an ordinal.
    [Fact]
    public void NamesStayUniqueWhateverTheModuleAndFunctionAreCalled()
    {
        ImmutableArray<MethodDefinitionModel> imports =
        [
            Import(1, "b#c", "a"), Import(2, "c", "a#b"), Import(3, "a#b#c", null),
            Import(4, "x", null), Import(5, "x", null), Import(6, "1.x", null), Import(7, "0.x", null),
        ];

        var names = _namer.Name(imports);

        Assert.Equal(imports.Length, names.Values.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void NoImportsHaveNoNamesAndAMissingListIsRejected()
    {
        Assert.Empty(_namer.Name([]));
        Assert.Throws<ArgumentNullException>("methods", () => _namer.Name(default));
    }

    private static EntityKey Key(int token, string assembly = "App") => new(new(assembly), 0x06000000 + token);

    private static MethodDefinitionModel Import(int token, string function, string? module, string assembly = "App") => new(
        Key(token, assembly), new(new(assembly), 0x02000001), "Method" + token, true,
        MethodSignatureModel.Create(CliValueKind.Void), 0)
    {
        JSImport = new(function, module),
    };
}
