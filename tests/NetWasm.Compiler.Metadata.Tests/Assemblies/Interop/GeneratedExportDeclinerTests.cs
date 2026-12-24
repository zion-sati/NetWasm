// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Metadata.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class GeneratedExportDeclinerTests
{
    private static readonly MethodSignatureModel Supported = new(CliTypeIdentity.FromStackKind(CliValueKind.I4), []);
    private static readonly MethodSignatureModel Unsupported =
        new(CliTypeIdentity.Named(new("Fixture"), "Fixture", "Odd", true), []);
    private static readonly IJavaScriptExportSignatureValidator Signatures = JavaScriptSignatureValidatorFactory.CreateExports();
    private static readonly InteropDeclarations Export = new() { Export = new(null) };

    [Fact]
    public void AGeneratedExportOfAnUnsupportedShapeIsDeclined()
    {
        using var image = AttributeImage.Strings([]);
        InteropDeclarations Decline(InteropDeclarations declarations, bool generated, MethodSignatureModel signature) =>
            new GeneratedExportDecliner(new Wrapped(generated), Signatures).Decline(image.Reader, default, "Go", signature, declarations);

        Assert.NotNull(Signatures.Validate(Unsupported, JavaScriptMarshalAs.None));
        Assert.Equal(new InteropDeclarations
        {
            Declined = new("JSExport", Signatures.Validate(Unsupported, JavaScriptMarshalAs.None)!),
        }, Decline(Export, true, Unsupported));
        Assert.Same(Export, Decline(Export, true, Supported));
        Assert.Same(Export, Decline(Export, false, Unsupported));
        var none = new InteropDeclarations();
        Assert.Same(none, Decline(none, true, Unsupported));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        using var image = AttributeImage.Strings([]);
        var decliner = new GeneratedExportDecliner(new Wrapped(true), Signatures);

        Assert.Throws<ArgumentNullException>("reader", () => decliner.Decline(null!, default, "Go", Supported, Export));
        Assert.Throws<ArgumentNullException>("signature", () => decliner.Decline(image.Reader, default, "Go", null!, Export));
        Assert.Throws<ArgumentNullException>("declarations", () => decliner.Decline(image.Reader, default, "Go", Supported, null!));
    }

    private sealed class Wrapped(bool wrapped) : IGeneratedExportWrapperFinder
    {
        public bool Find(MetadataReader reader, MethodDefinition method, string methodName) => wrapped;
    }
}
