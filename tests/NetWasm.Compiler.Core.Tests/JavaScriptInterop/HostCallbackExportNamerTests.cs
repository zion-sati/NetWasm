// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.JavaScriptInterop;

namespace NetWasm.Compiler.Core.Tests.JavaScriptInterop;

public sealed class HostCallbackExportNamerTests
{
    private readonly HostCallbackExportNamer _namer = new HostCallbackExportNamer(new JavaScriptImportNamer());

    [Fact]
    public void ACallbackIsNamedAfterItsImportAndParameter()
    {
        var import = Import("App", 6);

        var names = _namer.Name([import], [Callback(import, 0), Callback(import, 2)]);

        Assert.Equal("netwasm.callback.0.app.js#listen.0", names[(import.Key, 0)]);
        Assert.Equal("netwasm.callback.0.app.js#listen.2", names[(import.Key, 2)]);
    }

    // Each assembly numbers its own methods, so two of them can declare an import with the same token.
    [Fact]
    public void TheSameTokenInTwoAssembliesGivesTwoNames()
    {
        var (first, second) = (Import("App", 6), Import("Library", 6));

        var names = _namer.Name([first, second], [Callback(second, 0), Callback(first, 0)]);

        Assert.Equal("netwasm.callback.0.app.js#listen.0", names[(first.Key, 0)]);
        Assert.Equal("netwasm.callback.1.app.js#listen.0", names[(second.Key, 0)]);
    }

    [Fact]
    public void AnUnrelatedMethodThatShiftsTheTokensChangesNoName()
    {
        var (before, after) = (Import("App", 6), Import("App", 7));

        Assert.Equal(_namer.Name([before], [Callback(before, 0)]).Values, _namer.Name([after], [Callback(after, 0)]).Values);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        Assert.Throws<ArgumentNullException>("imports", () => new HostCallbackExportNamer(null!));
        Assert.Throws<ArgumentNullException>("callbacks", () => _namer.Name([], default));
    }

    private static HostCallbackDeclaration Callback(MethodDefinitionModel import, int parameter) =>
        new(import.Key, parameter, new(import, CliTypeIdentity.Named(import.Key.Assembly, "Tests", "Callback", false), [], import.Signature));

    private static MethodDefinitionModel Import(string assembly, int token) => new(
        new(new(assembly), 0x06000000 | token), new(new(assembly), 0x02000001), "Listen", true, MethodSignatureModel.Create(CliValueKind.Void), 0)
    {
        JSImport = new("listen", "app.js"),
    };
}
