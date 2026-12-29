// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeToolStampReaderTests
{
    [Fact]
    public void AReplacedToolChangesTheStampEvenAtTheSameSizeOrTime()
    {
        using var directory = new TemporaryDirectory();
        var tool = directory.PathTo("wasm-ld");
        var written = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var reader = new RuntimeToolStampReader();
        string Stamp(byte[] bytes, DateTime time)
        {
            File.WriteAllBytes(tool, bytes);
            File.SetLastWriteTimeUtc(tool, time);
            return reader.Read([tool]);
        }

        var first = Stamp([1, 2], written);

        Assert.Equal(first, Stamp([1, 2], written));
        Assert.NotEqual(first, Stamp([1, 2, 3], written));
        Assert.NotEqual(first, Stamp([1, 2], written.AddSeconds(1)));
    }

    // As Linux names a tool: a link to a link to the installed version.
    [Fact]
    public void AToolBehindLinksHasTheStampOfTheFileTheyLeadTo()
    {
        using var directory = new TemporaryDirectory();
        var written = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        string Version(string name, byte[] bytes)
        {
            var path = directory.PathTo(name);
            File.WriteAllBytes(path, bytes);
            File.SetLastWriteTimeUtc(path, written);
            return path;
        }
        var older = Version("wasm-ld-24", [1, 2]);
        var newer = Version("wasm-ld-25", [1, 2, 3]);
        var tool = directory.PathTo("wasm-ld");
        var alternative = directory.PathTo("alternative");
        File.CreateSymbolicLink(tool, alternative);
        File.CreateSymbolicLink(alternative, older);
        var reader = new RuntimeToolStampReader();

        Assert.Equal(reader.Read([older]), reader.Read([tool]));

        File.Delete(alternative);
        File.CreateSymbolicLink(alternative, newer);

        Assert.Equal(reader.Read([newer]), reader.Read([tool]));
        Assert.NotEqual(reader.Read([older]), reader.Read([tool]));

        File.Delete(newer);

        Assert.Equal(reader.Read([""]), reader.Read([tool]));
    }

    [Fact]
    public void AMissingToolHasAStampOfItsOwnAndOrderCounts()
    {
        using var directory = new TemporaryDirectory();
        var tool = directory.PathTo("wasm-ld");
        File.WriteAllBytes(tool, [1]);
        var reader = new RuntimeToolStampReader();

        Assert.Equal(reader.Read([""]), reader.Read([directory.PathTo("absent")]));
        Assert.NotEqual(reader.Read([]), reader.Read([""]));
        Assert.NotEqual(reader.Read([tool, ""]), reader.Read(["", tool]));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!));
    }
}
