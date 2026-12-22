// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class JSImportReaderTests
{
    private static readonly JSImportReader Reader = new();

    [Fact]
    public void AnImportNamesItsFunctionAndMayNameAModule()
    {
        using var function = AttributeImage.Strings(["go"]);
        using var both = AttributeImage.Strings(["go", "main.js"]);

        Assert.Equal(new InteropImportDeclaration("go", null), Reader.Read(function.Reader, function.Attribute, AttributeImage.Key));
        Assert.Equal(new InteropImportDeclaration("go", "main.js"), Reader.Read(both.Reader, both.Attribute, AttributeImage.Key));
        Assert.Throws<ArgumentNullException>("reader", () => Reader.Read(null!, default, AttributeImage.Key));
    }

    [Theory]
    [InlineData(" ", null, 0, false)]
    [InlineData("go", null, 1, false)]
    [InlineData("go", "main.js", 0, true)]
    public void AMalformedImportIsRejected(string name, string? module, int named, bool trailing)
    {
        using var image = AttributeImage.Strings(module is null ? [name] : [name, module], named: (ushort)named, trailing: trailing);

        AttributeImage.Rejects("JSImport must specify one non-empty function name, an optional module name, and no named arguments",
            () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key));
    }

    [Fact]
    public void AnImportWithoutItsPrologIsRejected()
    {
        using var image = AttributeImage.Strings(["go"], prolog: 0);

        AttributeImage.Rejects("JSImport has an invalid custom-attribute prolog",
            () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key));
    }
}
