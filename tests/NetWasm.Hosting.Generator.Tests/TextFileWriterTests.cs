// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text;
using NetWasm.Hosting.Generator;

namespace NetWasm.Hosting.Generator.Tests;

public sealed class TextFileWriterTests
{
    private readonly TextFileWriter _writer = new();

    [Fact]
    public void WritesBomlessUtf8AndCreatesTheOutputDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"netwasm-hosting-generator-{Guid.NewGuid():N}");
        var path = Path.Combine(root, "nested", "catalog.mjs");
        try
        {
            _writer.Write(path, "héllo");

            Assert.Equal(Encoding.UTF8.GetBytes("héllo"), File.ReadAllBytes(path));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void RejectsAMissingPathOrContent()
    {
        Assert.Throws<ArgumentException>(() => _writer.Write(" ", "value"));
        Assert.Throws<ArgumentNullException>(() => _writer.Write("output", null!));
    }
}
