// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text;
using NetWasm.Hosting.Generator;

namespace NetWasm.Hosting.Generator.Tests;

public sealed class TextFileReaderTests
{
    private readonly TextFileReader _reader = new();

    [Fact]
    public void ReadsUtf8()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, Encoding.UTF8.GetBytes("héllo"));

            Assert.Equal("héllo", _reader.Read(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsAMissingPath() => Assert.Throws<ArgumentException>(() => _reader.Read(""));
}
