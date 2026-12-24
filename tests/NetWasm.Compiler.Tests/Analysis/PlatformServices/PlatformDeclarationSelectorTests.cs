// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.PlatformServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.PlatformServices;

public sealed class PlatformDeclarationSelectorTests
{
    private static readonly PlatformDeclaration Own = Declaration("Application");
    private static readonly PlatformDeclaration Host = Declaration("Host");
    private static readonly PlatformDeclaration Other = Declaration("Other");

    private readonly PlatformDeclarationSelector _selector = new();

    [Fact]
    public void TheApplicationsOwnDeclarationTakesPrecedence() =>
        Assert.Equal(Own, _selector.Select([Host, Own, Other], Own.Assembly));

    [Fact]
    public void AnOnlyDeclarationIsThePlatform() => Assert.Equal(Host, _selector.Select([Host], Own.Assembly));

    [Fact]
    public void TwoPackagesDeclarationsAreAmbiguous()
    {
        var failure = Assert.Throws<CompilerException>(() => _selector.Select([Host, Other], Own.Assembly));

        Assert.Equal(DiagnosticCode.PlatformService, failure.Diagnostic.Code);
        Assert.Contains("'Host' and 'Other' declare one each", failure.Message);
    }

    private static PlatformDeclaration Declaration(string assembly) => new(new(assembly),
        new(new(assembly), 1, 1, CliTypeIdentity.Named(new("CoreLib"), "System", "Attribute", false), new([], [])));
}
