// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Interop;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class WitNameReaderTests
{
    private static readonly WitNameReader Reader = new();

    // Whether the attribute's constructor is another assembly's or this one's own.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoArgumentsNameAnInterfacesFunctionAndOneTheWorldsOwn(bool local)
    {
        using var two = AttributeImage.Strings(["wasi:clocks", "now"], local: local);
        using var one = AttributeImage.Strings(["now"], local: local);

        Assert.Equal(("wasi:clocks", "now"), Reader.Read(two.Reader, two.Attribute, AttributeImage.Key, "WitImport"));
        Assert.Equal(("", "now"), Reader.Read(one.Reader, one.Attribute, AttributeImage.Key, "WitImport"));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        using var image = AttributeImage.Strings(["now"]);

        Assert.Throws<ArgumentNullException>("reader", () => Reader.Read(null!, image.Attribute, AttributeImage.Key, "WitImport"));
        Assert.Throws<ArgumentNullException>("declaration", () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key, null!));
    }

    [Theory]
    [InlineData(null, "now", 0, false)]
    [InlineData("scope", " ", 0, false)]
    [InlineData("scope", "now", 1, false)]
    [InlineData("scope", "now", 0, true)]
    public void AMalformedNameIsRejected(string? scope, string name, int named, bool trailing)
    {
        using var image = AttributeImage.Strings([scope, name], named: (ushort)named, trailing: trailing);

        AttributeImage.Rejects("WitExport must specify an interface and non-empty function name with no named arguments",
            () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key, "WitExport"));
    }

    [Fact]
    public void AnEmptyInterfaceAndAMissingPrologAreRejected()
    {
        using var empty = AttributeImage.Strings(["", "now"]);
        using var image = AttributeImage.Strings(["scope", "now"], prolog: 0);

        AttributeImage.Rejects("WitImport names a world's own function with one argument: [WitImport(\"now\")]",
            () => Reader.Read(empty.Reader, empty.Attribute, AttributeImage.Key, "WitImport"));
        AttributeImage.Rejects("WitImport has an invalid custom-attribute prolog",
            () => Reader.Read(image.Reader, image.Attribute, AttributeImage.Key, "WitImport"));
    }
}
