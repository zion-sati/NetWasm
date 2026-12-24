// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class TextArtifactWriterTests
{
    private readonly TextArtifactWriter _writer = new();

    [Fact]
    public void AFileThatHoldsTheTextIsLeftAlone()
    {
        using var folder = new TemporaryFolder();
        var path = Path.Combine(folder.PathTo("new"), "list.txt");
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        _writer.Write(path, "one");
        File.SetLastWriteTimeUtc(path, old);
        _writer.Write(path, "one");
        Assert.Equal(old, File.GetLastWriteTimeUtc(path));

        _writer.Write(path, "two");
        Assert.Equal("two", File.ReadAllText(path));
        Assert.NotEqual(old, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => _writer.Write(" ", "text"));
        Assert.Throws<ArgumentNullException>(() => _writer.Write("list.txt", null!));
    }
}
