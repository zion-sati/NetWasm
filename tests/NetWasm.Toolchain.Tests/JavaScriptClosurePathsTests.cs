// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Toolchain.Resolution;

namespace NetWasm.Toolchain.Tests;

public sealed class JavaScriptClosurePathsTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "closure");

    [Fact]
    public void ResolvesAPathInsideItsRootOnly()
    {
        Assert.Equal(Path.Combine(Root, "lib", "a.js"), JavaScriptClosurePaths.ResolveContained(Root, "lib/a.js"));
        foreach (var path in new[] { Path.Combine(Root, "a.js"), ".", "..", "../a.js", "lib/../../a.js" })
            Assert.Throws<InvalidDataException>(() => JavaScriptClosurePaths.ResolveContained(Root, path));
    }

    [Theory]
    [InlineData("a//b", "unsafe")]
    [InlineData("./a", "unsafe")]
    [InlineData("a/../b", "unsafe")]
    [InlineData("a:b", "non-portable")]
    [InlineData("a;b", "non-portable")]
    [InlineData("a$(b", "non-portable")]
    [InlineData("a@(b", "non-portable")]
    [InlineData("a%(b", "non-portable")]
    [InlineData("a.", "non-portable")]
    [InlineData("a ", "non-portable")]
    [InlineData("a\u0001", "non-portable")]
    [InlineData("a\u007f", "non-portable")]
    [InlineData("lib/CON.js", "reserved")]
    [InlineData("prn", "reserved")]
    [InlineData("aux.txt", "reserved")]
    [InlineData("nul", "reserved")]
    [InlineData("com1.js", "reserved")]
    [InlineData("LPT9", "reserved")]
    public void RejectsAPathSomePlatformCannotHold(string path, string fault) =>
        Assert.Contains(fault, Assert.Throws<InvalidDataException>(() => JavaScriptClosurePaths.Normalize(path)).Message);

    [Theory]
    [InlineData("lib\\a.js", "lib/a.js")]
    [InlineData("comx.js", "comx.js")]
    [InlineData("com.js", "com.js")]
    [InlineData("com12", "com12")]
    public void NormalizesASeparatorAndKeepsTheRest(string path, string normalized) =>
        Assert.Equal(normalized, JavaScriptClosurePaths.Normalize(path));

    [Fact]
    public void AliasesShareOneKey()
    {
        Assert.Equal(JavaScriptClosurePaths.PortableKey("e\u0301.js"), JavaScriptClosurePaths.PortableKey("\u00c9.JS"));
        Assert.NotEqual(JavaScriptClosurePaths.PortableKey("a.js"), JavaScriptClosurePaths.PortableKey("b.js"));
    }
}
