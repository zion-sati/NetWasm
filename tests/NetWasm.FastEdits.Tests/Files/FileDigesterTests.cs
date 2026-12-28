// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.FastEdits.Files;
using Xunit;

namespace NetWasm.FastEdits.Tests.Files;

public sealed class FileDigesterTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void IsThatOfTheContent() => Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", new FileDigester().Digest(_folder.Write("a.txt", "abc")));

    [Fact]
    public void AFileThatIsGoneHasNone() => Assert.Null(new FileDigester().Digest(Path.Combine(_folder.Root, "none")));

    [Fact]
    public void AFileThatMayNotBeReadHasNone()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "Its owner can read it there.");
        var path = _folder.Write("a.txt", "abc");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.None);

        Assert.Null(new FileDigester().Digest(path));
    }
}
