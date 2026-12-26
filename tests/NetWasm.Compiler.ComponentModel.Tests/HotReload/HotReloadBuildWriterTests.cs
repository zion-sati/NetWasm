// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using NetWasm.Compiler.ComponentModel.HotReload;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class HotReloadBuildWriterTests
{
    private static readonly byte[] Empty = [0, 0x61, 0x73, 0x6d, 1, 0, 0, 0];

    [Fact]
    public void AModuleSaysWhichBuildItIs()
    {
        var written = Write(new("App", "12ab"));

        Assert.Equal(Empty, written[..8]);
        Assert.Equal(0, written[8]);
        Assert.EndsWith("\u0017netwasm.hotreload.build{\"program\":\"App\",\"build\":\"12ab\"}", Encoding.UTF8.GetString(written), StringComparison.Ordinal);
    }

    [Fact]
    public void APatchAlsoSaysWhichBuildItIsFor() => Assert.EndsWith("""{"program":"App","build":"12ab","from":"34cd"}""",
        Encoding.UTF8.GetString(Write(new("App", "12ab", "34cd"))), StringComparison.Ordinal);

    [Fact]
    public void AModuleNamedAgainHasOneName() =>
        Assert.Equal(Write(new("App", "2")), HotReloadBuildWriterFactory.Create().Write(Write(new("App", "1")), new("App", "2")));

    [Fact]
    public void ABuildsIdIsItsModules() => Assert.Equal("ba7816bf8f01cfea414140de5dae2223", HotReloadBuild.Identify("abc"u8));

    [Fact]
    public void NeedsItsInputs()
    {
        var writer = HotReloadBuildWriterFactory.Create();
        Assert.Throws<ArgumentNullException>("bytes", () => writer.Write(null!, new("App", "1")));
        Assert.Throws<ArgumentNullException>("build", () => writer.Write(Empty, null!));
    }

    private static byte[] Write(HotReloadBuild build) => HotReloadBuildWriterFactory.Create().Write(Empty, build);
}
