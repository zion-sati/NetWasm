// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Metadata.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class JavaScriptImportBinderTests
{
    private static readonly MethodSignatureModel Supported = new(CliTypeIdentity.FromStackKind(CliValueKind.I4), []);
    private static readonly MethodSignatureModel Unsupported =
        new(CliTypeIdentity.Named(new("Fixture"), "Fixture", "Odd", true), []);
    private static readonly InteropDeclarations Declared = new() { Import = new("go", null) };
    private static readonly InteropDeclarations Generated = Declared with { IsGenerated = true };

    [Fact]
    public void AnImportWithoutABodyIsTheHosts()
    {
        Assert.Same(Declared, Host.Bind(Declared, hasBody: false, Supported));
        Assert.Equal(new InteropDeclarations { UnboundImport = Declared.Import, RequiresHost = true },
            NoHost.Bind(Declared, hasBody: false, Supported));
    }

    [Fact]
    public void AGeneratedImportIsTheHostsWhenItsShapeIsSupported()
    {
        Assert.Equal(Generated with { SetsGeneratedBodyAside = true }, Host.Bind(Generated, hasBody: true, Supported));
        var declined = Host.Bind(Generated, hasBody: true, Unsupported);
        Assert.Null(declined.Import);
        Assert.Equal(("JSImport", Signatures.Validate(Unsupported, JavaScriptMarshalAs.None, false,
            JavaScriptBoundaryShapes.StandardDelegateInvoke)), (declined.Declined!.Attribute, declined.Declined.Reason));
        Assert.Equal(new InteropDeclarations { IsGenerated = true, RequiresHost = true }, NoHost.Bind(Generated, hasBody: true, Supported));
    }

    [Fact]
    public void AnyOtherMethodIsAsDeclared()
    {
        var none = new InteropDeclarations();

        Assert.Same(none, NoHost.Bind(none, hasBody: false, Supported));
        Assert.Same(Declared, NoHost.Bind(Declared, hasBody: true, Supported));
        Assert.Throws<ArgumentNullException>("declarations", () => Host.Bind(null!, true, Supported));
        Assert.Throws<ArgumentNullException>("signature", () => Host.Bind(none, true, null!));
    }

    private static readonly IJavaScriptImportSignatureValidator Signatures = JavaScriptSignatureValidatorFactory.CreateImports();

    private static JavaScriptImportBinder Host => new(JavaScriptImportBinding.HostInterop, Signatures);
    private static JavaScriptImportBinder NoHost => new(JavaScriptImportBinding.NoHost, Signatures);
}
