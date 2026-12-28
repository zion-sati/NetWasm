// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class LiteralItemTests
{
    private const string Name = "50%41/app%.wasm";

    [Fact]
    public void KeepsAPercentSign()
    {
        var item = LiteralItem.Of(Name);
        item.SetText("Path", "%2e");
        item.SetText("None", null);

        Assert.Equal(Name, item.ItemSpec);
        Assert.Equal("%2e", item.GetMetadata("Path"));
        Assert.Equal("", item.GetMetadata("None"));
    }

    [Fact]
    public void ACopyKeepsTheData()
    {
        var item = LiteralItem.Of(Name);
        item.SetText("Path", "%2e");

        Assert.Equal((Name, "%2e"), (LiteralItem.Copy(item).ItemSpec, LiteralItem.Copy(item).GetMetadata("Path")));
        Assert.Equal(("b%41", "%2e"), (LiteralItem.Copy(item, "b%41").ItemSpec, LiteralItem.Copy(item, "b%41").GetMetadata("Path")));
    }

    [Theory]
    [InlineData("50%41/a b#c.mjs", "/50%2541/a%20b%23c.mjs")]
    [InlineData("50%/a.mjs", "/50%25/a.mjs")]
    [InlineData("%00/%2500.mjs", "/%2500/%252500.mjs")]
    public void AnAddressLeadsToItsFile(string path, string address)
    {
        Assert.EndsWith(address, FileAddress.Of(path), System.StringComparison.Ordinal);
        Assert.Equal(Path.GetFullPath(path), new System.Uri(FileAddress.Of(path)).LocalPath);
    }
}
