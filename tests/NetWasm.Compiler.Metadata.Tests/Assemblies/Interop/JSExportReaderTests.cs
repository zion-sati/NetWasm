// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class JSExportReaderTests
{
    private static readonly JSExportReader Reader = new();

    [Fact]
    public void AnExportMayNameItself()
    {
        using var unnamed = AttributeImage.Strings([]);
        using var nameless = AttributeImage.Strings([null]);
        using var named = AttributeImage.Strings(["go"]);

        Assert.Equal([null, null, "go"], new[] { unnamed, nameless, named }
            .Select(image => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key).ExportName));
        Assert.Throws<ArgumentNullException>("reader", () => Reader.Read(null!, default, AttributeImage.Key));
    }

    [Theory]
    [InlineData(" ", 0, false)]
    [InlineData("go", 1, false)]
    [InlineData("go", 0, true)]
    public void AMalformedExportIsRejected(string name, int named, bool trailing)
    {
        using var image = AttributeImage.Strings([name], named: (ushort)named, trailing: trailing);

        AttributeImage.Rejects("JSExport may specify one non-empty export name and no named arguments",
            () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key));
    }

    [Fact]
    public void AnExportWithoutItsPrologIsRejected()
    {
        using var image = AttributeImage.Strings(["go"], prolog: 0);

        AttributeImage.Rejects("JSExport has an invalid custom-attribute prolog",
            () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key));
    }
}
